using Verse;

namespace ProjectMoonSweepers
{
    public enum MotherLinkKind
    {
        Core,       // La Mother elle-même
        Chamber,    // Chambre de création
        Pod,        // Capsule de conversion
    }

    public class CompProperties_MotherLink : CompProperties
    {
        public MotherLinkKind kind = MotherLinkKind.Chamber;

        public CompProperties_MotherLink()
        {
            this.compClass = typeof(CompMotherLink);
        }
    }

    /// <summary>
    /// Marque un bâtiment comme faisant partie de la structure physique de la
    /// Mother (Mother elle-même, Chambre de création, ou Capsule de conversion).
    /// Purement déclaratif — la logique de regroupement/liaison est gérée par
    /// MotherStructureManager (flood-fill sur les cellules adjacentes, calqué
    /// sur PipeNetManager).
    /// </summary>
    public class CompMotherLink : ThingComp
    {
        public CompProperties_MotherLink Props => (CompProperties_MotherLink)props;
        public MotherLinkKind Kind => Props.kind;

        // Rempli/mis à jour par MotherStructureManager à chaque reconstruction.
        public MotherNetwork network;

        /// <summary>
        /// True si ce lien fait partie des structures actives de sa Mother
        /// (dans la limite de capacité du niveau actuel). Un Chambre/Capsule
        /// au-delà de la capacité reste physiquement posée mais inactive.
        /// Le Core est toujours actif tant qu'il existe.
        /// </summary>
        public bool IsActive => network != null && network.IsActive(this);

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            MotherStructureManager mgr = parent.Map?.GetComponent<MotherStructureManager>();
            mgr?.NotifyLinkSpawned(this);
        }

        public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
        {
            base.PostDeSpawn(map, mode);
            MotherStructureManager mgr = map?.GetComponent<MotherStructureManager>();
            mgr?.NotifyLinkDespawned(this);
            network = null;
        }
    }
}
