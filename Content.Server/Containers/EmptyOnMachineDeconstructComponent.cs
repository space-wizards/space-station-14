namespace Content.Server.Containers;

/// <summary>
/// Empties a list of containers when the machine is deconstructed via MachineDeconstructedEvent.
/// </summary>
[RegisterComponent]
[Access(typeof(EmptyOnMachineDeconstructSystem))]
public sealed partial class EmptyOnMachineDeconstructComponent : Component
{
    [DataField]
    public HashSet<string> Containers = new();
}
