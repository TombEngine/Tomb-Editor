using CommunityToolkit.Mvvm.Messaging;
using TombEditor.Selection;
using TombLib;

namespace TombEditor.Tests.Selection;

/// <summary>
/// The sector selection of a level session: what it holds, what it announces on the messenger, and what it does once its session ended.
/// </summary>
[TestClass]
public sealed class SectorSelectionServiceTests
{
    private static readonly SectorSelection s_area = Area(1, 1, 3, 2);
    private static readonly SectorSelection s_otherArea = Area(4, 4, 4, 6);

    [TestMethod]
    public void EveryChangeIsAnnouncedOnce_WithTheSelectionBeforeAndAfter()
    {
        var messenger = new StrongReferenceMessenger();
        var service = new SectorSelectionService(messenger);
        List<SectorSelectionChangedMessage> selections = Record<SectorSelectionChangedMessage>(messenger);

        service.Select(s_area);
        service.Select(s_otherArea);
        service.Clear();

        CollectionAssert.AreEqual(
            new[] { new SectorSelectionChangedMessage(SectorSelection.None, s_area), new SectorSelectionChangedMessage(s_area, s_otherArea), new SectorSelectionChangedMessage(s_otherArea, SectorSelection.None) },
            selections);
        Assert.AreEqual(SectorSelection.None, service.Selected);
    }

    [TestMethod]
    public void TheSameSelectionAgainSendsNothing_ButMakesTheSectorsTheLastSelection()
    {
        var messenger = new StrongReferenceMessenger();
        var service = new SectorSelectionService(messenger);
        List<SectorSelectionChangedMessage> selections = Record<SectorSelectionChangedMessage>(messenger);

        service.Select(s_area);
        service.NoteObjectSelected();

        Assert.AreEqual(LastSelectionType.SpatialObject, service.LastKind);
        Assert.AreEqual(s_area, service.Selected, "Selecting an object leaves the sectors selected.");

        service.Select(s_area);

        Assert.AreEqual(1, selections.Count);
        Assert.AreEqual(LastSelectionType.Sector, service.LastKind);
    }

    [TestMethod]
    public void SelectingNoSectorsKeepsTheLastSelectionAsItWas()
    {
        var service = new SectorSelectionService(new StrongReferenceMessenger());

        service.Clear();

        Assert.AreEqual(LastSelectionType.None, service.LastKind);

        service.Select(s_area);
        service.Clear();

        Assert.AreEqual(LastSelectionType.Sector, service.LastKind);

        service.NoteObjectSelected();
        service.Select(SectorSelection.None);

        Assert.AreEqual(LastSelectionType.SpatialObject, service.LastKind);
    }

    [TestMethod]
    public void AHighlightHasAMessageOfItsOwn_AndLeavesTheSelectionAlone()
    {
        var messenger = new StrongReferenceMessenger();
        var service = new SectorSelectionService(messenger);
        List<SectorSelectionChangedMessage> selections = Record<SectorSelectionChangedMessage>(messenger);
        List<SectorHighlightChangedMessage> highlights = Record<SectorHighlightChangedMessage>(messenger);

        service.Highlight(s_area);
        service.Highlight(s_area);

        CollectionAssert.AreEqual(new[] { new SectorHighlightChangedMessage(SectorSelection.None, s_area) }, highlights);
        Assert.AreEqual(0, selections.Count);
        Assert.AreEqual(s_area, service.Highlighted);
        Assert.AreEqual(SectorSelection.None, service.Selected);
        Assert.AreEqual(LastSelectionType.None, service.LastKind);
    }

    [TestMethod]
    public void ARecipientThatSelectsAgain_LeavesTheSelectionAtItsValue()
    {
        var messenger = new StrongReferenceMessenger();
        var service = new SectorSelectionService(messenger);
        List<SectorSelectionChangedMessage> selections = Record<SectorSelectionChangedMessage>(messenger);
        var recipient = new object();

        messenger.Register<object, SectorSelectionChangedMessage>(recipient, (_, message) =>
        {
            if (message.Current == s_area)
                service.Select(s_otherArea);
        });

        service.Select(s_area);

        Assert.AreEqual(s_otherArea, service.Selected);
        CollectionAssert.AreEqual(new[] { new SectorSelectionChangedMessage(SectorSelection.None, s_area), new SectorSelectionChangedMessage(s_area, s_otherArea) }, selections);
    }

    [TestMethod]
    public void AServiceWhoseSessionEndedIgnoresChanges_AndSendsNothing()
    {
        var messenger = new StrongReferenceMessenger();
        var service = new SectorSelectionService(messenger);
        List<SectorSelectionChangedMessage> selections = Record<SectorSelectionChangedMessage>(messenger);
        List<SectorHighlightChangedMessage> highlights = Record<SectorHighlightChangedMessage>(messenger);

        service.Select(s_area);
        service.Dispose();

        service.Select(s_otherArea);
        service.Highlight(s_otherArea);
        service.NoteObjectSelected();

        Assert.AreEqual(1, selections.Count);
        Assert.AreEqual(0, highlights.Count);
        Assert.AreEqual(s_area, service.Selected);
        Assert.AreEqual(SectorSelection.None, service.Highlighted);
        Assert.AreEqual(LastSelectionType.Sector, service.LastKind);
    }

    private static SectorSelection Area(int x0, int z0, int x1, int z1)
        => new() { Start = new VectorInt2(x0, z0), End = new VectorInt2(x1, z1) };

    private static List<TMessage> Record<TMessage>(IMessenger messenger) where TMessage : class
    {
        var messages = new List<TMessage>();

        messenger.Register<List<TMessage>, TMessage>(messages, static (log, message) => log.Add(message));

        return messages;
    }
}
