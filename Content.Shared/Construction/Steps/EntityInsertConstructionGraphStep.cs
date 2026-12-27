using Robust.Shared.Containers;

namespace Content.Shared.Construction.Steps
{
    [ImplicitDataDefinitionForInheritors]
    public abstract partial class EntityInsertConstructionGraphStep : ConstructionGraphStep
    {
        /// <summary>
        /// A container ID to store the entity in.
        /// </summary>
        [DataField]
        public string Store { get; private set; } = string.Empty;

        /// <summary>
        /// How many of the entity is needed.
        /// </summary>
        [DataField]
        public int Amount { get; private set; } = 1;

        [MustCallBase]
        public virtual bool EntityValid(EntityUid uid, IEntityManager entityManager, IComponentFactory compFactory)
        {
            // If the entity can't be removed from its container, it's not valid
            var containerSys = entityManager.System<SharedContainerSystem>();
            return !containerSys.TryGetContainingContainer(uid, out var container) || containerSys.CanRemove(uid, container);
        }
    }
}
