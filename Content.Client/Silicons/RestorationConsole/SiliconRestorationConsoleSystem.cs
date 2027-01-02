using Content.Shared.Silicons.RestorationConsole;
using Content.Shared.Silicons.StationAi;
using Robust.Client.GameObjects;

namespace Content.Client.Silicons.RestorationConsole;

public sealed partial class SiliconRestorationConsoleSystem : SharedSiliconRestorationConsoleSystem
{
    [Dependency] private SharedUserInterfaceSystem _userInterface = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<Shared.Silicons.RestorationConsole.SiliconRestorationConsoleComponent, AppearanceChangeEvent>(OnAppearanceChange);
    }

    private void OnAppearanceChange(Entity<Shared.Silicons.RestorationConsole.SiliconRestorationConsoleComponent> ent, ref AppearanceChangeEvent args)
    {
        if (_userInterface.TryGetOpenUi(ent.Owner, SiliconRestorationConsoleUiKey.Key, out var bui))
        {
            bui?.Update<SiliconRestorationConsoleBoundUserInterfaceState>();
        }
    }
}
