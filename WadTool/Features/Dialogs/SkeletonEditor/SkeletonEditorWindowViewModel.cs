#nullable enable

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using Nickelony.Toolkit.MessageBox;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Numerics;
using TombLib.GeometryIO;
using TombLib.Input;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.Services;
using TombLib.Utils;
using TombLib.Wad;
using TombLib.Wad.Catalog;
using TombLib.Wad.SkeletonEditing;
using TombLib.WPF;
using TombLib.WPF.Dialogs;
using TombLib.WPF.ViewModels;
using WadTool.Controls;
using WadTool.Editors;
using WadTool.Notifications;
using WadTool.Operations;
using WadTool.Services;
using WadTool.Sessions;

namespace WadTool.Features.Dialogs.SkeletonEditor;

/// <summary>
/// Edits a clone of a moveable's mesh tree
/// (bone hierarchy, per-bone pivot / lighting / mesh, optional skin) using the WPF
/// <see cref="PanelRenderingSkeleton"/> 3D view, committing back to the wad on OK.
/// </summary>
public partial class SkeletonEditorWindowViewModel : DialogViewModel
{
    private readonly EditorSession _session;
    private readonly Configuration _configuration;
    private readonly IEditorLauncher _editors;
    private readonly Wad2 _wad;
    private readonly WadMoveable _moveable;
    private readonly EditorStateHistory<SkeletonState> _history;

    private PanelRenderingSkeleton? _panel;
    private List<WadMeshBoneNode> _bones = new();
    private Dictionary<WadMeshBoneNode, BoneTreeNode> _nodesDictionary = new();
    private WadMeshBoneNode? _lastBone;
    private bool _initializing = true;

    // What the user can change, as it was when the editor opened.
    private SkeletonState? _openedState;

    [ObservableProperty] private double _translationX;
    [ObservableProperty] private double _translationY;
    [ObservableProperty] private double _translationZ;
    [ObservableProperty] private int _lightTypeIndex;

    [ObservableProperty] private bool _drawGizmo = true;
    [ObservableProperty] private bool _drawGrid = true;

    [ObservableProperty] private bool _skinVisible;
    [ObservableProperty] private string _skinText = string.Empty;

    [ObservableProperty] private bool _popChecked;
    [ObservableProperty] private bool _pushChecked;

    public ObservableCollection<BoneTreeNode> RootNodes { get; } = new();

    /// <summary>Gets the notifications of the editor, which its window shows as a popup over the 3D view.</summary>
    public NotificationService Notifications { get; } = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="SkeletonEditorWindowViewModel"/> class over an editor session whose target is a moveable of a wad. The mesh file prompts read the
    /// wad of the target, and the launcher opens the mesh editor on a mesh of the skeleton or to choose one of the wad.
    /// </summary>
    public SkeletonEditorWindowViewModel(EditorSession session, Configuration configuration, IEditorLauncher editors)
    {
        _session = session;
        _configuration = configuration;
        _editors = editors;
        _wad = session.Target.Wad;
        _moveable = _wad.Moveables[(WadMoveableId)((WadObjectTarget)session.Target).Id].Clone();

        _history = new EditorStateHistory<SkeletonState>(WadToolUndoManager.Of(session), GetState, RestoreState);

        Title = "Skeleton editor";
    }

    /// <summary>The working copy of the moveable, whose key frames follow the bones.</summary>
    internal WadMoveable WorkingMoveable => _moveable;

    /// <summary>Gets the undo and the redo of the editor.</summary>
    public EditorHistory History => _history;

    /// <summary>Called by the window once the rendering panel is hosted.</summary>
    public void AttachPanel(PanelRenderingSkeleton panel)
    {
        _panel = panel;
        panel.InitializeRendering(_configuration, _wad.GameVersion);
        panel.BonePicked += OnBonePicked;
        panel.BoneOffsetMoved += OnBoneOffsetMoved;
        panel.MouseDown += OnPanelMouseDown;

        // The view shows the meshes of the skin in place of dummy meshes, and every other bone with its own mesh.
        var skinId = new WadMoveableId(TrCatalog.GetMoveableSkin(_wad.GameVersion, _moveable.Id.TypeId));
        var shown = _wad.Moveables.TryGetValue(skinId, out WadMoveable? skin) ? _moveable.ReplaceDummyMeshes(skin) : _moveable;

        _bones = [.. _moveable.Bones.Zip(shown.Bones, static (bone, shownBone) => new WadMeshBoneNode(bone, IsSameMesh(bone.Mesh, shownBone.Mesh) ? null : shownBone.Mesh))];

        RebuildTree();
        panel.Skeleton = _bones;

        if (_panel.SelectedNode is null && RootNodes.Count > 0)
        {
            _panel.SelectedNode = RootNodes[0].BoneNode;
            RootNodes[0].IsSelected = true;
        }

        _initializing = false;
        UpdateUI();
        _openedState = GetState();
        _history.Start();
    }

    private static bool IsSameMesh(WadMesh first, WadMesh second)
        => first.Name == second.Name && first.Hash == second.Hash;

    private SkeletonState GetState()
        => new([.. _bones.Select(SkeletonState.Bone.Of)], _moveable.Skin, SelectedBone);

    private void RestoreState(SkeletonState state)
    {
        bool isSameTree = state.Bones.Select(static bone => (bone.Node, bone.Link)).SequenceEqual(_bones.Select(static node => (node, node.Bone.OpCode)));

        if (!isSameTree)
        {
            RestoreOrder(state.Bones.Select(static bone => bone.Node).ToList());

            foreach (var bone in state.Bones)
                bone.Restore();

            _lastBone = state.Selected;
            RebuildTree();
        }

        // Building the tree rounds the offsets, so they come after it.
        foreach (var bone in state.Bones)
        {
            bone.Restore();
            _nodesDictionary[bone.Node].Text = GetBoneName(bone.Node);
        }

        _moveable.Skin = state.Skin;

        if (RootNodes.Count > 0)
            UpdateSkeletonMatrices(RootNodes[0], Matrix4x4.Identity);

        if (_panel is not null)
        {
            _panel.Skeleton = _bones;
            _panel.SelectedNode = state.Selected;
            _panel.UpdateModel();
        }

        SyncTreeSelectionFromPanel();
        UpdateUI();
    }

    // Deletes, puts back and swaps bones until they are the given ones. The rotations of the key frames follow each of these edits; the weights come back with the meshes of the state.
    private void RestoreOrder(IReadOnlyList<WadMeshBoneNode> bones)
    {
        for (int i = _bones.Count - 1; i >= 0; i--)
        {
            if (!bones.Contains(_bones[i]))
                RemoveBone(i);
        }

        for (int i = 0; i < bones.Count; i++)
        {
            int place = _bones.IndexOf(bones[i]);

            if (place < 0)
                SkeletonEdits.Restore(_bones, i, bones[i], bones[i].DeletedRotations, _moveable.Animations);
            else if (place != i)
                SkeletonEdits.Swap(_bones, i, place, _moveable.Animations);
        }
    }

    private void RemoveBone(int index)
    {
        var node = _bones[index];
        node.DeletedRotations = SkeletonEdits.Remove(_bones, index, _moveable.Animations);
    }

    public void Detach()
    {
        if (_panel is null)
            return;

        _panel.BonePicked -= OnBonePicked;
        _panel.BoneOffsetMoved -= OnBoneOffsetMoved;
        _panel.MouseDown -= OnPanelMouseDown;
    }

    // A drag of the gizmo is one step, which the next press of a button ends.
    private void OnPanelMouseDown(object? sender, PointerEventArgs e)
        => _history.EndEdit();

    private void OnBoneOffsetMoved(object? sender, EventArgs e)
    {
        OnBoneOffsetMoved();
        _history.Commit((SelectedBone, nameof(PanelRenderingSkeleton.BoneOffsetMoved)));
    }

    private void OnBoneOffsetMoved()
    {
        UpdateUI();
        if (RootNodes.Count > 0)
            UpdateSkeletonMatrices(RootNodes[0], Matrix4x4.Identity);
    }

    private void OnBonePicked(object? sender, EventArgs e)
    {
        UpdateUI();
        SyncTreeSelectionFromPanel();
        _history.NoteSelection();
    }

    // ---- Selection ----

    /// <summary>Called by the window when the tree selection changes.</summary>
    public void SelectTreeNode(BoneTreeNode? node)
    {
        if (_panel is null || node is null)
            return;

        _panel.SelectedNode = node.BoneNode;
        UpdateUI();
        _history.NoteSelection();
    }

    /// <summary>Selects the tree node matching the panel's current bone (after a 3D pick).</summary>
    public void SyncTreeSelectionFromPanel()
    {
        if (_panel?.SelectedNode is null)
            return;

        if (_nodesDictionary.TryGetValue(_panel.SelectedNode, out BoneTreeNode? node))
            node.IsSelected = true;
    }

    private WadMeshBoneNode? SelectedBone => _panel?.SelectedNode;

    // ---- Tree building ----

    /// <summary>
    /// Tree label for a bone: list index, stack opcode, bone name and the mesh it drives.
    /// The mesh name matters because several bones often share a name but differ by mesh.
    /// </summary>
    private string GetBoneName(WadMeshBoneNode bone)
    {
        string op = bone.Bone?.OpCode switch
        {
            WadLinkOpcode.Pop => "POP ",
            WadLinkOpcode.Push => "PUSH ",
            WadLinkOpcode.Read => "READ ",
            _ => ""
        };

        string boneName = (bone.Bone?.Name ?? "<no bone>") + " (" + (bone.DisplayMesh?.Name ?? "<no mesh>") + ")";
        return _bones.FindIndex(b => b == bone) + ": " + op + boneName;
    }

    private void RebuildTree()
    {
        RootNodes.Clear();
        _nodesDictionary = new Dictionary<WadMeshBoneNode, BoneTreeNode>();

        if (_bones.Count == 0)
            return;

        var rootNode = new BoneTreeNode(_bones[0], GetBoneName(_bones[0]));
        RootNodes.Add(rootNode);
        _nodesDictionary.Add(_bones[0], rootNode);

        var parents = SkeletonEdits.GetParents(_bones.ConvertAll(static node => node.Bone.OpCode));

        for (int j = 1; j < _bones.Count; j++)
        {
            var boneNode = _bones[j];
            var translation = boneNode.Bone.Translation;
            var newNode = new BoneTreeNode(boneNode, GetBoneName(boneNode));

            _nodesDictionary.Add(boneNode, newNode);
            boneNode.Bone.Translation = new Vector3((int)translation.X, (int)translation.Y, (int)translation.Z);

            // A bone whose link finds no parent is a root of its own, which the save warns about.
            if (parents[j] is { } parent)
                _nodesDictionary[_bones[parent]].Children.Add(newNode);
            else
                RootNodes.Add(newNode);
        }

        if (RootNodes.Count > 0)
            UpdateSkeletonMatrices(RootNodes[0], Matrix4x4.Identity);

        // Nodes are expanded by default; re-select the remembered bone.
        if (_lastBone is not null && _nodesDictionary.TryGetValue(_lastBone, out BoneTreeNode? last))
            last.IsSelected = true;
    }

    private void UpdateSkeletonMatrices(BoneTreeNode current, Matrix4x4 parentTransform)
    {
        current.BoneNode.GlobalTransform = current.BoneNode.Bone.Transform * parentTransform;
        foreach (var child in current.Children)
            UpdateSkeletonMatrices(child, current.BoneNode.GlobalTransform);
    }

    /// <summary>Rebuilds the tree after a structural change and refreshes the panel.</summary>
    private void ReloadAfterChange(WadMeshBoneNode? lastBone, bool updateModel)
    {
        _lastBone = lastBone;
        RebuildTree();

        if (_panel is null)
            return;

        _panel.Skeleton = _bones;
        if (updateModel)
            _panel.UpdateModel();
        _panel.Invalidate();
    }

    private void UpdateUI()
    {
        bool previous = _initializing;
        _initializing = true;

        SkinVisible = EngineSpec.OfOrUnknown(_wad.GameVersion).Wads.HasSkinnedMeshes;
        SkinText = "Skin: " + (_moveable.Skin?.Name ?? "None");

        if (SelectedBone is not null)
        {
            TranslationX = SelectedBone.Bone.Translation.X;
            TranslationY = SelectedBone.Bone.Translation.Y;
            TranslationZ = SelectedBone.Bone.Translation.Z;
            LightTypeIndex = SelectedBone.Bone.Mesh.LightingType == WadMeshLightingType.Normals ? 0 : 1;
            PopChecked = SelectedBone.Bone.OpCode is WadLinkOpcode.Pop or WadLinkOpcode.Read;
            PushChecked = SelectedBone.Bone.OpCode is WadLinkOpcode.Push or WadLinkOpcode.Read;
            _panel?.Invalidate();
        }

        _initializing = previous;
    }

    // ---- Pivot / lighting setters ----

    partial void OnTranslationXChanged(double value) => SetTranslation(0, value);
    partial void OnTranslationYChanged(double value) => SetTranslation(1, value);
    partial void OnTranslationZChanged(double value) => SetTranslation(2, value);

    private void SetTranslation(int axis, double value)
    {
        if (_initializing || SelectedBone is null)
            return;

        var t = SelectedBone.Bone.Translation;
        SelectedBone.Bone.Translation = axis switch
        {
            0 => new Vector3((float)value, t.Y, t.Z),
            1 => new Vector3(t.X, (float)value, t.Z),
            _ => new Vector3(t.X, t.Y, (float)value)
        };
        OnBoneOffsetMoved();
        _history.Commit((SelectedBone, axis));
    }

    partial void OnLightTypeIndexChanged(int value)
    {
        if (_initializing || SelectedBone is null)
            return;

        SelectedBone.Bone.Mesh.LightingType = value == 0 ? WadMeshLightingType.Normals : WadMeshLightingType.VertexColors;
        _panel?.Invalidate();
        _history.Commit();
    }

    partial void OnDrawGizmoChanged(bool value)
    {
        if (_panel is null) return;
        _panel.DrawGizmo = value;
        _panel.Invalidate();
    }

    partial void OnDrawGridChanged(bool value)
    {
        if (_panel is null) return;
        _panel.DrawGrid = value;
        _panel.Invalidate();
    }

    // ---- Structural bone operations ----

    [RelayCommand]
    private void TogglePop()
    {
        if (SelectedBone is null)
            return;

        SelectedBone.Bone.OpCode ^= WadLinkOpcode.Pop;
        ReloadAfterChange(SelectedBone, updateModel: false);
        _history.Commit();
    }

    [RelayCommand]
    private void TogglePush()
    {
        if (SelectedBone is null)
            return;

        SelectedBone.Bone.OpCode ^= WadLinkOpcode.Push;
        ReloadAfterChange(SelectedBone, updateModel: false);
        _history.Commit();
    }

    [RelayCommand]
    private void MoveBoneUp()
    {
        if (SelectedBone is null)
            return;

        int oldIndex = _bones.IndexOf(SelectedBone);
        if (oldIndex <= 0)
            return;

        SwapBones(oldIndex, oldIndex - 1);
        ReloadAfterChange(_bones[oldIndex - 1], updateModel: false);
        _history.Commit();
    }

    [RelayCommand]
    private void MoveBoneDown()
    {
        if (SelectedBone is null)
            return;

        int oldIndex = _bones.IndexOf(SelectedBone);
        if (oldIndex == _bones.Count - 1 || oldIndex < 0)
            return;

        SwapBones(oldIndex, oldIndex + 1);
        ReloadAfterChange(_bones[oldIndex + 1], updateModel: false);
        _history.Commit();
    }

    private void SwapBones(int first, int second)
    {
        SkeletonEdits.Swap(_bones, first, second, _moveable.Animations);
        ChangeWeights(mesh => BoneWeights.Swap(mesh, first, second));
    }

    // The weights of the vertices follow the bones. A mesh whose weights change is replaced by a copy, because the steps of the history hold the old one.
    private void ChangeWeights(Func<WadMesh, WadMesh> change)
    {
        foreach (var node in _bones)
            node.SetMeshes(change(node.Bone.Mesh), node.SkinMesh);

        if (_moveable.Skin is { } skin)
            _moveable.Skin = change(skin);
    }

    private void InsertNewBone(WadMesh mesh, WadMeshBoneNode parentNode)
    {
        var bone = new WadBone { Mesh = mesh, Name = "Bone_" + mesh.Name, OpCode = WadLinkOpcode.NotUseStack };
        var node = new WadMeshBoneNode(bone);

        int index = _bones.IndexOf(parentNode);

        if (index < 0 && _bones.Count > 0)
            return;

        // The weights of the new mesh are its own, so the other meshes change before it is one of them.
        ChangeWeights(other => BoneWeights.Insert(other, index + 1));
        SkeletonEdits.Insert(_bones, index + 1, node, _moveable.Animations);
        ReloadAfterChange(node, updateModel: true);
        _history.Commit();
    }

    private void ReplaceExistingBone(WadMesh mesh, WadMeshBoneNode node)
    {
        var oldMeshes = GetMeshes();

        ReplaceMesh(mesh, node);
        _history.Commit();

        if (DescribeOldBoxes(oldMeshes) is { } warning)
            Notifications.Notify(warning, PopupType.Warning);
    }

    private List<WadMesh> GetMeshes()
        => _bones.ConvertAll(static node => node.Bone.Mesh);

    private string? DescribeOldBoxes(IReadOnlyList<WadMesh> oldMeshes)
    {
        // The moveable gets its bones only when the editor saves.
        var edited = new WadMoveable(_moveable.Id);
        edited.Bones.AddRange(_bones.Select(static node => node.Bone));
        edited.Animations.AddRange(_moveable.Animations);

        return AnimationBoxFit.Describe(_wad, edited, oldMeshes);
    }

    private void ReplaceMesh(WadMesh mesh, WadMeshBoneNode node)
    {
        if (mesh.Name.StartsWith("TeMov_"))
        {
            string[] tokens = mesh.Name.Split('_');
            Vector3 offset = new(float.Parse(tokens[2]), float.Parse(tokens[3]), float.Parse(tokens[4]));
            for (int i = 0; i < mesh.VertexPositions.Count; i++)
                mesh.VertexPositions[i] -= offset;
        }

        node.ReplaceMesh(mesh);
        ReloadAfterChange(node, updateModel: true);
        UpdateUI();
    }

    [RelayCommand]
    private void DeleteBone()
    {
        if (SelectedBone is null)
            return;

        if (_nodesDictionary.Count <= 1)
        {
            UserDialogs.Show("Root bone can't be deleted.", "Warning",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        var theNode = SelectedBone;

        if (UserDialogs.Show(Owner, "Are you really sure to delete bone '" + theNode.Bone.Name + "'?\n" +
                                "Angles associated to this bone will be deleted from all keyframes of all animations.",
                                "Delete bone", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != MessageBoxOutcome.Yes)
            return;

        int index = _bones.IndexOf(theNode);

        if (index < 0)
            return;

        int? parent = SkeletonEdits.GetParents(_bones.ConvertAll(static node => node.Bone.OpCode))[index];

        RemoveBone(index);
        ChangeWeights(mesh => BoneWeights.Remove(mesh, index, parent));

        // Select the previous bone so the panel never keeps pointing at the deleted one.
        var neighbor = _bones.Count == 0 ? null : _bones[Math.Max(index - 1, 0)];

        ReloadAfterChange(neighbor, updateModel: false);

        if (_panel is not null)
            _panel.SelectedNode = neighbor;

        UpdateUI();
        _history.Commit();
    }

    [RelayCommand]
    private void RenameBone()
    {
        if (SelectedBone is null)
            return;

        var theNode = SelectedBone;
        string result = InputBox.Show(Owner, "Rename bone", "Insert the name of the bone:", theNode.Bone.Name);
        if (!string.IsNullOrEmpty(result))
        {
            theNode.Bone.Name = result;
            if (_nodesDictionary.TryGetValue(theNode, out BoneTreeNode? node))
                node.Text = GetBoneName(theNode);
            _panel?.Invalidate();
            _history.Commit();
        }
    }

    [RelayCommand]
    private void AddChildBoneFromFile()
    {
        if (SelectedBone is null)
            return;

        var mesh = MeshFilePrompts.Import(_wad, _configuration, Notifications, Owner);
        if (mesh is null)
            return;

        InsertNewBone(mesh, SelectedBone);
    }

    [RelayCommand]
    private void AddChildBoneFromWad2()
    {
        if (SelectedBone is null)
            return;

        WadMesh? chosen = _editors.ChooseMesh(_session, Owner);
        if (chosen is null)
            return;

        InsertNewBone(chosen.Clone(), SelectedBone);
    }

    [RelayCommand]
    private void ReplaceBoneFromFile()
    {
        if (SelectedBone is null)
            return;

        var mesh = MeshFilePrompts.Import(_wad, _configuration, Notifications, Owner);
        if (mesh is null)
            return;

        ReplaceExistingBone(mesh, SelectedBone);
    }

    [RelayCommand]
    private void ReplaceBoneFromWad2()
    {
        if (SelectedBone is null)
            return;

        WadMesh? chosen = _editors.ChooseMesh(_session, Owner);
        if (chosen is null)
            return;

        ReplaceExistingBone(chosen.Clone(), SelectedBone);
    }

    [RelayCommand]
    private void EditMesh()
    {
        if (SelectedBone is null)
            return;

        var theNode = SelectedBone;
        WadMesh? edited = _editors.EditMesh(_session, theNode.Bone.Mesh.Clone(), Owner);
        if (edited is null || edited.HasSameContent(theNode.Bone.Mesh))
            return;

        ReplaceExistingBone(edited.Clone(), theNode);
    }

    [RelayCommand]
    private void ReplaceAllBonesFromFile()
    {
        FileDialog dialog = new OpenFileDialog
        {
            InitialDirectory = PathC.GetDirectoryNameTry(_wad.FileName),
            FileName = PathC.GetFileNameTry(_wad.FileName),
            Filter = BaseGeometryImporter.FileExtensions.GetFilter(),
            Title = "Select a 3D file that you want to see imported."
        };
        if (dialog.ShowDialog(Owner) != true)
            return;

        var viewModel = new GeometryIOSettingsWindowViewModel(IOSettingsPresets.GeometryImportSettingsPresets);
        viewModel.SelectPreset(_configuration.GeometryIO_LastUsedGeometryImportPresetName);

        DialogHost.Show(viewModel, Owner);

        if (viewModel.DialogResult != true)
            return;

        _configuration.GeometryIO_LastUsedGeometryImportPresetName = viewModel.SelectedPreset?.Name;

        var settings = viewModel.GetCurrentSettings();
        var meshes = WadMeshImporter.ImportEach(dialog.FileName, settings, _wad.MeshTexInfosUnique.FirstOrDefault(), EngineSpec.OfOrUnknown(_wad.GameVersion).Wads.UvMappedPageSize);
        if (meshes is null || meshes.Count == 0)
        {
            Notifications.Notify("No meshes were imported. Selected 3D file is broken or has no valid data.", PopupType.Warning);
            return;
        }

        ReplaceMeshes(meshes);
    }

    // Internal for the tests, which have no file dialog and no import window.
    internal void ReplaceMeshes(IReadOnlyList<WadMesh> meshes)
    {
        int meshCount = Math.Min(meshes.Count, _bones.Count);
        string? problem = null;

        if (meshes.Count > _bones.Count)
            problem = "Mesh count is higher in imported model. Only first " + _bones.Count + " will be imported.";
        else if (meshes.Count < _bones.Count)
            problem = "Mesh count is lower in imported model. Only meshes up to " + meshes.Count + " will be replaced.";

        var oldMeshes = GetMeshes();

        for (int i = 0; i < meshCount; i++)
            ReplaceMesh(meshes[i], _bones[i]);

        _history.Commit();

        // The window shows one message at a time, so both go into one.
        string message = string.Join("\n\n", new[] { problem, DescribeOldBoxes(oldMeshes) }.OfType<string>());

        if (message.Length > 0)
            Notifications.Notify(message, problem is null ? PopupType.Warning : PopupType.Error);
    }

    [RelayCommand]
    private void ExportMesh()
    {
        if (SelectedBone is not null)
            MeshFilePrompts.Export(SelectedBone.Bone.Mesh, _wad, _configuration, Notifications, Owner);
    }

    [RelayCommand]
    private void SetToAll()
    {
        var lightType = LightTypeIndex == 0 ? WadMeshLightingType.Normals : WadMeshLightingType.VertexColors;
        foreach (var node in _bones)
            node.Bone.Mesh.LightingType = lightType;
        UpdateUI();
        _history.Commit();
    }

    [RelayCommand]
    private void SetSkin()
    {
        var mesh = MeshFilePrompts.Import(_wad, _configuration, Notifications, Owner);
        if (mesh is null)
            return;

        if (_bones.All(static node => !node.Bone.Mesh.Hidden))
        {
            if (UserDialogs.Show(Owner, "Do you want to hide all unskinned meshes for this model?\n" +
                                    "You can unhide them later in the mesh editor.", "Hide unskinned meshes",
                                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == MessageBoxOutcome.Yes)
                _bones.ForEach(static node => node.Bone.Mesh.Hidden = true);
        }

        _moveable.Skin = mesh;
        UpdateUI();
        _history.Commit();
    }

    [RelayCommand]
    private void ClearSkin()
    {
        _moveable.Skin = null;
        UpdateUI();
        _history.Commit();
    }

    [RelayCommand]
    private void Save()
    {
        if (!SaveChanges())
            return;

        RequestClose(true);
    }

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
        // A bone that was moved away and back left copies of the meshes with weights.
        if (DialogResult == true || (_openedState is not null && GetState().HasSameContent(_openedState)))
            return true;

        var answer = UserDialogs.Show(Owner, AppLocalization.Instance["WadTool.SkeletonEditor.MsgUnsavedChanges"],
            "Confirm", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);

        if (answer is not (MessageBoxOutcome.Yes or MessageBoxOutcome.No) || (answer == MessageBoxOutcome.Yes && !SaveChanges()))
            return false;

        RecordResult(answer == MessageBoxOutcome.Yes);

        return true;
    }

    private bool SaveChanges()
    {
        int numPop = _bones.Count(b => b.Bone.OpCode == WadLinkOpcode.Pop);
        int numPush = _bones.Count(b => b.Bone.OpCode == WadLinkOpcode.Push);

        // More PUSH than POP is fine; the opposite leaks into previous moveables in the list.
        string? problem = numPop > numPush ? "you have added more POP than PUSH" : RootNodes.Count > 1 ? "you must have a single bone as root" : null;

        if (problem is not null && UserDialogs.Show(Owner, "Your mesh tree is unbalanced, " + problem + ".\nDo you want to save it anyway?",
                "Warning", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != MessageBoxOutcome.OK)
        {
            return false;
        }

        _moveable.Bones.Clear();
        foreach (var bone in _bones)
            _moveable.Bones.Add(bone.Bone);

        _wad.Moveables[_moveable.Id] = _moveable;
        _moveable.Version = DataVersion.GetNext();

        _session.Target.Document.MarkUnsaved();
        return true;
    }

    private static IWindowOwner Owner => WPFUtils.GetWindowOwner();
}
