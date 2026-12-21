#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Nickelony.Toolkit.MessageBox;
using System;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using TombLib.WPF.Services;
using TombLib.WPF.Services.Abstract;
using WadTool.Controls;
using WadTool.Editors;
using WadTool.Notifications;
using WadTool.Services;
using WadTool.Sessions;

namespace WadTool.Features.Dialogs.MeshEditor;

/// <summary>
/// The mesh editor: a viewport of the mesh with its toolbar, the mode of the editing tools, the status and the closing of the window. Its areas are parts of their own: the mesh
/// list of the tree mode (<see cref="Tree"/>), the texturing (<see cref="TextureList"/>), the vertex modes (<see cref="VertexTools"/>), the face attributes
/// (<see cref="FaceAttributes"/>) and the sphere (<see cref="Sphere"/>).
/// </summary>
/// <remarks>
/// One view model serves three tools: the editor of every mesh of a wad (tree mode, live edits that need no Cancel), the editor of one mesh that a parent editor gives and takes
/// back, and the mesh chooser of the skeleton editor (no editing tools).
/// </remarks>
public partial class MeshEditorWindowViewModel : DialogViewModel
{
    private readonly MeshEditorContext _context;
    private readonly WadToolClass _tool;

    // Resolved only when the 3D panel attaches, so building the view model needs no Direct3D device.
    private readonly WadMesh? _singleMesh;
    private readonly IWadObjectId? _focusObjectId;

    private bool _initializing = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CancelVisible))]
    private bool _showEditingTools = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CancelVisible))]
    private bool _treeMode;

    [ObservableProperty] private string _statusText = string.Empty;
    [ObservableProperty] private int _editingModeIndex;
    [ObservableProperty] private bool _showExtra;
    [ObservableProperty] private string _extraLabel = "Show all";
    [ObservableProperty] private bool _previewActive;

    // Toolbar toggles
    [ObservableProperty] private bool _wireframe;
    [ObservableProperty] private bool _alphaTest;
    [ObservableProperty] private bool _bilinear;
    [ObservableProperty] private bool _drawAxis;
    [ObservableProperty] private bool _hidden;
    [ObservableProperty] private bool _undoEnabled;
    [ObservableProperty] private bool _redoEnabled;
    [ObservableProperty] private bool _editingEnabled;
    [ObservableProperty] private bool _meshIoEnabled;

    /// <summary>Initializes the editor in its session (a wad, or a parent editor that gives the mesh or asks for one); the tool object serves the animated textures.</summary>
    public MeshEditorWindowViewModel(EditorSession session, WadToolClass tool, WadTool.Configuration configuration,
        WadMesh? mesh = null, IWadObjectId? focusObjectId = null, IColorPickerService? colorPickerService = null)
    {
        _context = new MeshEditorContext(session, Notifications);
        _tool = tool;
        Configuration = configuration;
        _singleMesh = mesh;
        _focusObjectId = focusObjectId;

        Tree = new MeshEditorTree(_context.Wad);
        TextureList = new MeshEditorTextureList(_context, configuration);
        VertexTools = new MeshEditorVertexTools(_context, colorPickerService ?? new ColorPickerService());
        FaceAttributes = new MeshEditorFaceAttributes(_context, TextureList);
        Sphere = new MeshEditorSphere(_context);

        TextureList.Replaced += UpdateUI;
        FaceAttributes.FacesPainted += UpdateStatusLabel;

        // Opened for a wad object (main menu), WinForms shows the Materials and Animated textures tools for TombEngine only.
        if (_focusObjectId is not null)
            TextureList.ShowTextureTools = _context.Wad.GameVersion == TombLib.LevelData.TRVersion.Game.TombEngine;
    }

    /// <summary>Gets the application configuration (used by the window to persist its placement).</summary>
    public WadTool.Configuration Configuration { get; }

    /// <summary>Gets the notifications of the editor, which its window shows as a popup over the 3D view.</summary>
    public NotificationService Notifications { get; } = new();

    /// <summary>Gets the mesh list of the tree mode.</summary>
    public MeshEditorTree Tree { get; }

    /// <summary>Gets the texturing area.</summary>
    public MeshEditorTextureList TextureList { get; }

    /// <summary>Gets the vertex modes: remap, normals and shades, effects and weights.</summary>
    public MeshEditorVertexTools VertexTools { get; }

    /// <summary>Gets the face attributes mode.</summary>
    public MeshEditorFaceAttributes FaceAttributes { get; }

    /// <summary>Gets the sphere mode.</summary>
    public MeshEditorSphere Sphere { get; }

    /// <summary>Realtime tree editing has nothing to cancel, so the Cancel button is hidden there.</summary>
    public bool CancelVisible => !(TreeMode && ShowEditingTools);

    /// <summary>Set on close; read by single-mesh callers.</summary>
    public WadMesh? SelectedMesh { get; set; }

    // Combo index to MeshEditingMode: 0 FaceAttributes, 1 VertexRemap, 2 VertexColorsAndNormals, 3 VertexEffects, 4 VertexWeights, 5 Sphere.
    public bool IsFaceMode => EditingModeIndex == 0;
    public bool IsRemapMode => EditingModeIndex == 1;
    public bool IsColorsMode => EditingModeIndex == 2;
    public bool IsEffectsMode => EditingModeIndex == 3;
    public bool IsWeightsMode => EditingModeIndex == 4;
    public bool IsSphereMode => EditingModeIndex == 5;

    /// <summary>Called by the window once both viewports are ready.</summary>
    public void AttachPanels(PanelRenderingMesh panelMesh, PanelTextureMap panelTextureMap)
    {
        _context.Attach(panelMesh, panelTextureMap);

        _context.Session.Messenger.Register<MeshEditorWindowViewModel, UndoStackChangedMessage>(this, static (vm, message) => vm.OnUndoStackChanged(message));
        panelMesh.ElementChanged += (_, elementIndex) => HandleElementChanged(elementIndex);
        _context.Undo.MessageSent += OnUndoMessageSent;
        panelMesh.InitializeRendering(_context.Undo, Configuration, _context.Wad.GameVersion);
        panelTextureMap.Initialize(Configuration);

        ReadConfig();
        PrepareUI(panelMesh, _singleMesh);

        if (_focusObjectId is not null)
            Tree.Focus(_focusObjectId);

        // The mode combo already shows its first item, so no change notification would ever set the viewport mode.
        if (ShowEditingTools)
            panelMesh.EditingMode = (MeshEditingMode)(EditingModeIndex + 1);

        _initializing = false;
        UpdateUI();
        TextureList.Repopulate();
    }

    public void Detach()
    {
        _context.Session.Messenger.UnregisterAll(this);
        _context.Undo.MessageSent -= OnUndoMessageSent;
    }

    /// <summary>Called by the window when the texture map's selection changed.</summary>
    public void NotifyTextureSelectionChanged()
        => UpdateStatusLabel();

    /// <summary>Esc handling: clear the picked element and texture selection.</summary>
    public void ClearSelection()
    {
        if (_context.Panel is not null)
            _context.Panel.CurrentElement = -1;

        if (_context.TextureMap is not null)
            _context.TextureMap.SelectedTexture = TextureArea.None;
    }

    /// <summary>Called by the window when the tree selection changes.</summary>
    public void SelectTreeNode(MeshEditorTreeNode? node)
    {
        if (node?.FirstMeshNode() is not { WadMesh: { } mesh } meshNode || _context.Panel is not { } panel)
            return;

        SaveCurrentMesh();

        if (mesh == panel.Mesh)
            return;

        _context.Undo.ClearAll();
        panel.Mesh = mesh;
        Tree.CurrentNode = meshNode;

        Sphere.Read();
        UpdateUI();
        TextureList.Repopulate();
    }

    // Internal for the tests, which drive the editor without its viewports (they need the graphics device).
    internal void OnUndoStackChanged(UndoStackChangedMessage message)
    {
        UndoEnabled = message.UndoPossible;
        RedoEnabled = message.RedoPossible;
        _context.Changes.OnUndoStackChanged(message);

        SaveCurrentMesh();
        UpdateUI();
        UpdateMeshTreeName();
    }

    private void ReadConfig()
    {
        AlphaTest = Configuration.MeshEditor_AlphaTest;
        DrawAxis = Configuration.MeshEditor_DrawGrid;
        Bilinear = Configuration.MeshEditor_Bilinear;
        Wireframe = Configuration.MeshEditor_Wireframe;
    }

    private void PrepareUI(PanelRenderingMesh panel, WadMesh? mesh)
    {
        if (mesh is null)
        {
            TreeMode = true;
            Tree.Build();

            // Tree mode always lists all textures.
            TextureList.AllTextures = true;
            TextureList.ShowAllTexturesButton = false;
        }
        else
        {
            TreeMode = false;
            panel.Mesh = mesh;
            Sphere.Read();
        }
    }

    // In tree mode the mesh of the viewport goes back into its object at every edit and when another mesh is selected.
    private void SaveCurrentMesh()
    {
        if (!TreeMode || _context.Panel is not { } panel)
            return;

        _context.Changes.MarkPut(Tree.Put(panel.Mesh));
    }

    private void UpdateMeshTreeName()
    {
        if (!TreeMode || _context.Panel?.Mesh is not { } mesh)
            return;

        Tree.Rename(mesh);
    }

    // The undo stack tells why it ignored an undo or a redo of this editor.
    private void OnUndoMessageSent(object? sender, UndoManager.UndoManagerMessageEventArgs e)
        => Notifications.Notify(e.Message, PopupType.Warning);

    // A click on an element of the viewport (or its release, with -1): the part of the mode paints it or reads from it.
    private void HandleElementChanged(int newIndex)
    {
        if (_context.Panel is not { } panel)
            return;

        switch (panel.EditingMode)
        {
            case MeshEditingMode.VertexRemap:
                if (newIndex == -1)
                    return;

                UpdateUI();
                break;

            case MeshEditingMode.VertexEffects:
                if (newIndex == -1)
                    return;

                VertexTools.EditEffects(panel, newIndex);
                break;

            case MeshEditingMode.VertexWeights:
                if (newIndex == -1)
                    return;

                VertexTools.EditWeight(panel, newIndex);
                break;

            case MeshEditingMode.VertexColorsAndNormals:
                if (newIndex == -1)
                    return;

                VertexTools.EditColor(panel, newIndex);
                break;

            case MeshEditingMode.FaceAttributes:
                if (newIndex == -1)
                    return;

                FaceAttributes.Edit(panel, newIndex);
                break;

            case MeshEditingMode.Sphere:
                Sphere.Read();
                break;
        }

        if (panel.EditingMode != MeshEditingMode.VertexRemap && panel.EditingMode != MeshEditingMode.Sphere)
            UpdateUI();
    }

    // ---- UI sync ----

    private void UpdateUI()
    {
        if (_context.Panel is not { } panel)
            return;

        EditingEnabled = panel.Mesh is not null;
        VertexTools.UpdateRemap(panel);

        Wireframe = panel.WireframeMode;
        AlphaTest = panel.AlphaTest;
        ShowExtra = panel.DrawExtraInfo;

        Hidden = panel.Mesh?.Hidden ?? false;

        if (!ShowEditingTools)
            panel.EditingMode = MeshEditingMode.None;

        ExtraLabel = (MeshEditingMode)(EditingModeIndex + 1) switch
        {
            MeshEditingMode.FaceAttributes => "Show sheen",
            MeshEditingMode.VertexColorsAndNormals => "Show all normals",
            MeshEditingMode.VertexEffects => "Show all values",
            MeshEditingMode.VertexRemap => "Show all numbers",
            MeshEditingMode.VertexWeights => "Show all weights",
            MeshEditingMode.Sphere => "Show gizmo",
            _ => "Show all"
        };

        FaceAttributes.EnsureBlendMode();
        MeshIoEnabled = _context.PanelWithMesh is not null;

        UpdateStatusLabel();
        panel.InvalidateMesh();
    }

    private void UpdateStatusLabel()
    {
        if (_context.Panel is null)
            return;

        var prompt = string.Empty;
        var mesh = _context.PanelWithMesh?.Mesh;

        if (mesh is not null)
        {
            prompt += mesh.VertexPositions.Count + " vertices, " + mesh.Polys.Count + " face" + (mesh.Polys.Count > 1 ? "s" : "");

            if (mesh.Polys.Count < 1024)
            {
                int textureCount = mesh.TextureAreas.Count;
                prompt += ", " + textureCount + " texture info" + (textureCount > 1 ? "s" : "");
            }

            prompt += ". ";
        }

        if (_context.TextureMap is not null && _context.TextureMap.SelectedTexture != TextureArea.None)
        {
            var quad = _context.TextureMap.SelectedTexture.GetRect();
            prompt += "Selected texture: " + quad.Start + " to " + quad.End;
        }

        StatusText = prompt;
        Title = "Mesh editor" + (mesh is null ? "" : " - " + mesh.Name);

        if (!TreeMode && _context.Changes.HasEdits)
            Title += " *";
    }

    // ---- Property change reactions ----

    partial void OnTreeModeChanged(bool value)
        => TextureList.TreeMode = value;

    partial void OnEditingModeIndexChanged(int value)
    {
        if (_context.Panel is null)
            return;

        PreviewActive = false;
        _context.Panel.EditingMode = (MeshEditingMode)(value + 1);
        OnPropertyChanged(nameof(IsFaceMode));
        OnPropertyChanged(nameof(IsRemapMode));
        OnPropertyChanged(nameof(IsColorsMode));
        OnPropertyChanged(nameof(IsEffectsMode));
        OnPropertyChanged(nameof(IsWeightsMode));
        OnPropertyChanged(nameof(IsSphereMode));
        UpdateUI();
    }

    partial void OnHiddenChanged(bool value)
    {
        if (_initializing || _context.Panel?.Mesh is not { } mesh || mesh.Hidden == value)
            return;

        mesh.Hidden = value;
        _context.Changes.MarkEdited();
        UpdateUI();
    }

    partial void OnPreviewActiveChanged(bool value)
    {
        if (_context.Panel is null)
            return;

        if (value)
            _context.Panel.StartPreview();
        else
            _context.Panel.StopPreview();
    }

    partial void OnShowExtraChanged(bool value)
    {
        if (_context.Panel is null)
            return;

        _context.Panel.DrawExtraInfo = value;

        if (!_initializing)
            UpdateUI();
    }

    // ---- Toolbar ----

    [RelayCommand]
    private void Undo()
    {
        _context.Undo.Undo();
        TextureList.RepopulateIfChanged();
    }

    [RelayCommand]
    private void Redo()
    {
        _context.Undo.Redo();
        TextureList.RepopulateIfChanged();
    }

    partial void OnWireframeChanged(bool value)
    {
        if (_initializing || _context.Panel is null)
            return;

        Configuration.MeshEditor_Wireframe = _context.Panel.WireframeMode = value;
        UpdateUI();
    }

    partial void OnAlphaTestChanged(bool value)
    {
        if (_initializing || _context.Panel is null)
            return;

        Configuration.MeshEditor_AlphaTest = _context.Panel.AlphaTest = value;
        UpdateUI();
    }

    partial void OnBilinearChanged(bool value)
    {
        if (_initializing || _context.Panel is null)
            return;

        Configuration.MeshEditor_Bilinear = _context.Panel.Bilinear = value;
        UpdateUI();
    }

    partial void OnDrawAxisChanged(bool value)
    {
        if (_initializing || _context.Panel is null)
            return;

        Configuration.MeshEditor_DrawGrid = _context.Panel.DrawGrid = value;
        UpdateUI();
    }

    [RelayCommand]
    private void ResetCamera()
        => _context.Panel?.ResetCamera();

    [RelayCommand]
    private void ImportMesh()
    {
        var mesh = MeshFilePrompts.Import(_context.Wad, Configuration, Notifications, _context.Owner);

        if (mesh is null || _context.Panel is not { } panel)
            return;

        _context.Undo.PushMeshChanged(panel);
        panel.Mesh = mesh;
        SaveCurrentMesh();
        Sphere.Read();
        UpdateUI();
        TextureList.Repopulate();
    }

    [RelayCommand]
    private void ExportMesh()
    {
        if (_context.Panel is { } panel)
            MeshFilePrompts.Export(panel.Mesh, _context.Wad, Configuration, Notifications, _context.Owner);
    }

    [RelayCommand]
    private void Rename()
    {
        if (_context.Panel is not { Mesh: not null } panel)
            return;

        string? result = InputBox.Show(_context.Owner, "Edit mesh name", "Mesh name:", panel.Mesh.Name);

        if (string.IsNullOrEmpty(result) || panel.Mesh.Name.Equals(result, StringComparison.InvariantCultureIgnoreCase))
            return;

        _context.Undo.PushMeshChanged(panel);
        panel.Mesh.Name = result;
        SaveCurrentMesh();
        UpdateUI();
        UpdateMeshTreeName();
    }

    // Selects the next mesh of the list, after the current one, with a face that uses the selected area of the texture map, and picks that face.
    [RelayCommand]
    private void FindTexture()
    {
        if (!TreeMode || _context.Panel is not { } panel || _context.TextureMap is not { } map)
            return;

        if (map.SelectedTexture == TextureArea.None)
        {
            Notifications.Notify("Please select valid texture area", PopupType.Error);
            return;
        }

        if (Tree.FindTexture(map.VisibleTexture, map.SelectedTexture.GetRect()) is not { } found)
        {
            Notifications.Notify("No meshes with any textures from enclosed area were found.", PopupType.Info);
            return;
        }

        Tree.Select(found.Node);

        if (Tree.CurrentNode != found.Node)
            SelectTreeNode(found.Node);

        panel.SelectElement(found.Face, true);
        Tree.ShowSelection();
    }

    // Opens the animated texture editor, which offers the textures that the user loaded too.
    [RelayCommand]
    private void AnimationRanges()
    {
        var context = new WadToolAnimatedTexturesContext(_tool, TextureList.UserTextures);
        var textureMap = new WpfAnimatedTextureMapView(_tool, Configuration);
        var viewModel = new TombLib.WPF.Features.AnimatedTextures.AnimatedTexturesWindowViewModel(context, textureMap);

        // The mark is raised at once, whatever the outer editor does with its own window afterwards.
        AnimatedTextureChanges.Run(_tool, () => DialogHost.Show(viewModel, _context.Owner, new DialogPlacement(Configuration, "FormAnimatedTextures")));
    }

    // ---- Close ----

    [RelayCommand]
    private void Ok()
        => RequestClose(true);

    [RelayCommand]
    private void Cancel()
    {
        // Like closing the window, cancel asks what to do with unsaved changes.
        if (CanClose())
            RequestClose(DialogResult == true);
    }

    /// <summary>Asks about unsaved changes, and returns false to keep the window open.</summary>
    public override bool CanClose()
    {
        bool ok = DialogResult == true;

        if (!TreeMode && !ok && _context.Changes.HasEdits)
        {
            var result = UserDialogs.Show(_context.Owner, "You have unsaved changes. Do you want to save changes to current mesh?",
                "Confirm", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);

            switch (result)
            {
                case MessageBoxOutcome.Yes:
                    ok = true;
                    break;

                case MessageBoxOutcome.No:
                    ok = false;
                    break;

                default:
                    return false;
            }
        }

        // Make the resolved decision visible to callers that read DialogResult after the dialog.
        RecordResult(ok);

        return true;
    }

    /// <summary>
    /// Saves the mesh of an accepted editor, whichever way the window closed, and tells the document state of its wad of a change only when the editor edited something
    /// (<see cref="MeshEditorChanges"/>). The animated textures that the editor opens set the mark themselves, at once. The undo stack of the editor ends with its session.
    /// </summary>
    public override void OnClosed()
    {
        if (!TreeMode && DialogResult != true)
            return;

        SaveCurrentMesh();
        SelectedMesh = _context.Panel?.Mesh;
        _context.Changes.Commit(_context.Session.Target.Document);
    }
}
