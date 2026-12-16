namespace Content.Shared.Body;

public abstract partial class IVisualOrganComponent : Component
{
    /// <summary>
    /// If the overlay will be removed when the organ is removed from the body.
    /// </summary>
    [DataField]
    public bool RemoveOverlayOnDropped;

    [DataField]
    public bool OrganInitialized;
}
