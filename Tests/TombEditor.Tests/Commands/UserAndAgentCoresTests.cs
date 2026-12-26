using Microsoft.Extensions.DependencyInjection;
using System.Numerics;
using System.Reflection;
using TombEditor.Commands;
using TombEditor.Commands.Objects;
using TombEditor.Composition;
using TombEditor.Sessions;
using TombEditor.Tests.Infrastructure;
using TombLib;
using TombLib.LevelData;

namespace TombEditor.Tests.Commands;

/// <summary>
/// The cores that exist twice: the ones of the user select what they made, the ones of an agent leave the selection of the user alone. A class names the ones that it runs, so no
/// registration can swap them.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class UserAndAgentCoresTests
{
    private static readonly SectorRect s_portal = new(5, 5, 6, 6);

    private static readonly (Type User, Type Agent)[] s_pairs =
    [
        (typeof(UserObjectServices), typeof(AgentObjectServices)),
        (typeof(UserRoomServices), typeof(AgentRoomServices)),
        (typeof(UserSectorServices), typeof(AgentSectorServices))
    ];

    [TestMethod]
    public void TheCoresOfTheUserAndOfTheAgentAreRegisteredAsThemselvesOnly()
    {
        ServiceDescriptor[] services = [.. new ServiceCollection().AddTombEditorCommandServices()];

        foreach ((Type user, Type agent) in s_pairs)
        {
            foreach (Type core in new[] { user, agent })
            {
                ServiceDescriptor own = services.Single(service => service.ServiceType == core);

                Assert.AreEqual(core, own.ImplementationType, core.Name);
                Assert.AreEqual(ServiceLifetime.Scoped, own.Lifetime, core.Name);
            }

            Type[] shared = [user.BaseType!, .. user.GetInterfaces().Where(type => type.IsAssignableFrom(agent))];

            Assert.IsFalse(user.IsAssignableFrom(agent) || agent.IsAssignableFrom(user), user.Name);
            Assert.IsFalse(services.Any(service => shared.Contains(service.ServiceType)), $"What {user.Name} and {agent.Name} have in common does not say whose cores they are.");
        }
    }

    [TestMethod]
    public void ACommandGroupTakesTheCoresOfTheAgent_AndAnInteractiveCommandThoseOfTheUser()
    {
        Type[] users = [.. s_pairs.Select(static pair => pair.User)];
        Type[] agents = [.. s_pairs.Select(static pair => pair.Agent)];
        Type[] shared = [.. s_pairs.SelectMany(static pair => new[] { pair.User.BaseType! }.Concat(pair.User.GetInterfaces()))];
        Type[] groups = [.. typeof(CommandGroupContributor).Assembly.GetTypes().Where(static type => !type.IsAbstract && type.IsAssignableTo(typeof(CommandGroupContributor)))];
        Type[] interactive = [.. new ServiceCollection().AddTombEditorInteractiveCommands().Select(static service => service.ServiceType)];

        Assert.IsTrue(groups.Any(group => TakenBy(group).Intersect(agents).Any()), "The command groups are read.");
        Assert.IsTrue(interactive.Any(command => TakenBy(command).Intersect(users).Any()), "The interactive commands are read.");

        Assert.AreEqual(string.Empty, NamesOf(groups, [.. users, .. shared]), "A command group runs the cores of the agent.");
        Assert.AreEqual(string.Empty, NamesOf(interactive, [.. agents, .. shared]), "An interactive command runs the cores of the user.");

        static string NamesOf(IEnumerable<Type> classes, Type[] forbidden)
            => string.Join(", ", classes.Where(type => TakenBy(type).Intersect(forbidden).Any()).Select(static type => type.Name));
    }

    [TestMethod]
    public void APortalOfTheUserEndsTheSelectionOfSectors_AndOneOfTheAgentLeavesItAlone()
    {
        Assert.IsFalse(IsSelectionKept(static workspace => workspace.Get<UserSectorServices>()));
        Assert.IsTrue(IsSelectionKept(static workspace => workspace.Get<AgentSectorServices>()));

        static bool IsSelectionKept(Func<Workspace, SectorServices> getCores)
        {
            using Workspace workspace = Workspace.Create(TRVersion.Game.TRNG);

            workspace.Level.Rooms[1] = new Room(workspace.Level, 8, 8, Vector3.Zero, "Upper") { Position = new VectorInt3(4, 3072, 4) };

            var selected = new SectorSelection { Region = new RectangleInt2(1, 1, 2, 2) };

            workspace.Selection.SelectSectors(selected);
            getCores(workspace).AddPortal(new AddPortalArguments(0, s_portal));

            Assert.AreEqual(1, workspace.Level.Rooms[0].Portals.Count());

            return workspace.Selection.Sectors == selected;
        }
    }

    [TestMethod]
    public void AnObjectOfTheUserIsSelected_AndOneOfTheAgentLeavesTheSelectionAlone()
    {
        Assert.IsTrue(IsSelected(static workspace => workspace.Get<UserObjectServices>()));
        Assert.IsFalse(IsSelected(static workspace => workspace.Get<AgentObjectServices>()));

        static bool IsSelected(Func<Workspace, ObjectServices> getCores)
        {
            using Workspace workspace = Workspace.Create();
            Room room = workspace.Level.Rooms[0];

            Assert.IsNull(workspace.Selection.Object);

            ObjectInstance added = getCores(workspace).Add(room, new VectorInt2(2, 2), AddableObjectKind.Camera, null, null);

            Assert.AreSame(added, room.Objects.Single());

            return ReferenceEquals(workspace.Selection.Object, added);
        }
    }

    [TestMethod]
    public void ARoomOfTheUserIsSelected_AndOneOfTheAgentLeavesTheSelectionAlone()
    {
        Func<RoomServices, RoomResult>[] makes =
        [
            static cores => cores.Add(new AddRoomArguments()),
            static cores => cores.Duplicate(new RoomArguments(0)),
            static cores => cores.CreateAdjoining(new CreateAdjoiningRoomArguments(0, RoomSide.Up))
        ];

        foreach (Func<RoomServices, RoomResult> make in makes)
        {
            Assert.IsTrue(IsSelected(static workspace => workspace.Get<UserRoomServices>(), make));
            Assert.IsFalse(IsSelected(static workspace => workspace.Get<AgentRoomServices>(), make));
        }

        static bool IsSelected(Func<Workspace, RoomServices> getCores, Func<RoomServices, RoomResult> make)
        {
            using Workspace workspace = Workspace.Create();
            Room before = workspace.Room;

            Room made = workspace.Level.Rooms[make(getCores(workspace)).Room]!;

            Assert.AreNotSame(before, made);
            Assert.IsTrue(workspace.Selection.Room == made || workspace.Selection.Room == before);

            return workspace.Selection.Room == made;
        }
    }

    // The services that a class takes by constructor, also as a handle on the service of the open level.
    private static IEnumerable<Type> TakenBy(Type type)
        => type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .SelectMany(static constructor => constructor.GetParameters())
            .Select(static parameter => parameter.ParameterType)
            .Select(static taken => taken.IsGenericType && taken.GetGenericTypeDefinition() == typeof(ICurrent<>) ? taken.GetGenericArguments()[0] : taken);
}
