namespace Content.Shared.Damage.Systems;

[Flags]
public enum DamageModel
{
    None = 0,
    Injurable = 1 << 0,
}
