using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace ProjectMoonSweepers
{
    /// <summary>
    /// Capsule de conversion : bâtiment-conteneur où un pawn à terre peut
    /// être déposé pour être converti en Sweeper (voir CompConversionPod
    /// pour la logique de progression/conversion). Le filtre d'acceptation
    /// (colons / prisonniers / hostiles) est configurable par le joueur via
    /// trois gizmos, un peu comme un filtre de stockage mais pour des pawns.
    /// </summary>
    public class Building_ConversionPod : Building, IThingHolder
    {
        private ThingOwner<Pawn> innerContainer;

        // Filtre configurable — par défaut on n'accepte que les prisonniers,
        // le cas le plus sûr / le moins susceptible d'être déclenché par erreur.
        public bool acceptColonists = false;
        public bool acceptPrisoners = true;
        public bool acceptHostiles = false;

        public Building_ConversionPod()
        {
            innerContainer = new ThingOwner<Pawn>(this, false);
        }

        public Pawn ContainedPawn => innerContainer.Count > 0 ? innerContainer[0] : null;
        public bool HasContents => innerContainer.Count > 0;

        // === IThingHolder ===
        public ThingOwner GetDirectlyHeldThings() => innerContainer;
        public void GetChildHolders(List<IThingHolder> outChildren) =>
            ThingOwnerUtility.AppendThingHoldersFromThings(outChildren, GetDirectlyHeldThings());

        /// <summary>
        /// True si ce pawn correspond au filtre configuré. Exige toujours
        /// que le pawn soit à terre (Downed) — jamais de conversion d'un
        /// pawn conscient et debout, même consentant. Exige aussi que la
        /// Capsule soit reliée (adjacence, capacité) à une Mother active :
        /// sans Mother, la Capsule ne fait rien.
        /// </summary>
        public bool CanAcceptPawn(Pawn p)
        {
            if (p == null || !p.Downed || p.Dead) return false;
            if (HasContents) return false;
            if (SweeperUtils.IsSweeper(p)) return false; // déjà un Sweeper
            if (GetComp<CompConversionPod>()?.IsLinked != true) return false;

            if (p.IsPrisonerOfColony) return acceptPrisoners;
            if (p.Faction == Faction.OfPlayer) return acceptColonists;
            // Ni prisonnier de la colonie, ni colon : considéré "hostile/autre"
            // (visiteur, ennemi à terre non capturé, etc.)
            return acceptHostiles;
        }

        public bool TryAcceptPawn(Pawn p)
        {
            if (!CanAcceptPawn(p)) return false;
            return innerContainer.TryAddOrTransfer(p);
        }

        public void EjectContents()
        {
            if (!HasContents) return;
            innerContainer.TryDropAll(InteractionCell.IsValid ? InteractionCell : Position, Map, ThingPlaceMode.Near);
        }

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo g in base.GetGizmos()) yield return g;

            yield return new Command_Toggle
            {
                defaultLabel = "PM_ConversionPod_AcceptColonists".Translate(),
                icon = ContentFinder<Texture2D>.Get("UI/Icons/Xenotypes/Xenotype_Sweeper", false) ?? BaseContent.BadTex,
                isActive = () => acceptColonists,
                toggleAction = () => acceptColonists = !acceptColonists,
            };
            yield return new Command_Toggle
            {
                defaultLabel = "PM_ConversionPod_AcceptPrisoners".Translate(),
                icon = ContentFinder<Texture2D>.Get("UI/Icons/Xenotypes/Xenotype_Sweeper", false) ?? BaseContent.BadTex,
                isActive = () => acceptPrisoners,
                toggleAction = () => acceptPrisoners = !acceptPrisoners,
            };
            yield return new Command_Toggle
            {
                defaultLabel = "PM_ConversionPod_AcceptHostiles".Translate(),
                icon = ContentFinder<Texture2D>.Get("UI/Icons/Xenotypes/Xenotype_Sweeper", false) ?? BaseContent.BadTex,
                isActive = () => acceptHostiles,
                toggleAction = () => acceptHostiles = !acceptHostiles,
            };

            if (HasContents)
            {
                yield return new Command_Action
                {
                    defaultLabel = "PM_ConversionPod_Eject".Translate(),
                    defaultDesc = "PM_ConversionPod_EjectDesc".Translate(),
                    icon = ContentFinder<Texture2D>.Get("UI/Commands/PM_CancelProduction", false) ?? BaseContent.BadTex,
                    action = () => GetComp<CompConversionPod>()?.EjectWithPenalty()
                };
            }
        }

        public override string GetInspectString()
        {
            string baseStr = base.GetInspectString();
            CompConversionPod comp = GetComp<CompConversionPod>();

            string status;
            if (comp != null && !comp.IsLinked)
                status = "PM_ConversionPod_NotLinked".Translate();
            else if (!HasContents)
                status = "PM_ConversionPod_Idle".Translate();
            else if (comp != null && comp.IsConverting)
                status = "PM_ConversionPod_Converting".Translate(Mathf.RoundToInt(comp.Progress * 100f));
            else
                status = ContainedPawn?.LabelShort ?? "";

            return string.IsNullOrEmpty(baseStr) ? status : $"{baseStr}\n{status}";
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Deep.Look(ref innerContainer, "PM_innerContainer", this);
            Scribe_Values.Look(ref acceptColonists, "PM_acceptColonists", false);
            Scribe_Values.Look(ref acceptPrisoners, "PM_acceptPrisoners", true);
            Scribe_Values.Look(ref acceptHostiles, "PM_acceptHostiles", false);
        }

        public override void DeSpawn(DestroyMode mode = DestroyMode.Vanish)
        {
            GetComp<CompConversionPod>()?.EjectWithPenalty();
            EjectContents(); // filet de sécurité si le comp n'a pas pu s'en charger
            base.DeSpawn(mode);
        }
    }
}
