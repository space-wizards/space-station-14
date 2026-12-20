using Robust.Shared.GameStates;

namespace Content.Shared.Rockhill;

/// <summary>Server-authorized deep-shadow concealment. The owner still draws their own silhouette.</summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class RockhillConcealmentComponent : Component
{
    [AutoNetworkedField] public bool Concealed;
    [AutoNetworkedField] public bool AttackReveal;
    [AutoNetworkedField] public int Skill;
    [AutoNetworkedField] public TimeSpan ChangedAt;

    public static bool IsConcealed(IEntityManager entities, EntityUid uid) =>
        entities.TryGetComponent<RockhillConcealmentComponent>(uid, out var comp) && comp.Concealed;
}
