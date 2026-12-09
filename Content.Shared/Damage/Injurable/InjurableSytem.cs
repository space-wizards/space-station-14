using Content.Shared.Damage.Components;

namespace Content.Shared.Damage.Systems;

public sealed partial class InjurableSystem : IDamageModelSystem
{
    [Dependency] private DamageableSystem _damageable = default!;

    [Dependency] private EntityQuery<DamageableComponent> _damageableQuery = default!;
}
