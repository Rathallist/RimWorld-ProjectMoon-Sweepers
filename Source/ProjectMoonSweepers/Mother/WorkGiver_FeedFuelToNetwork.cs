using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace ProjectMoonSweepers
{
    /// <summary>
    /// Donne aux colons/Sweepers le travail de porter un stack de Carburant
    /// Vital (objet) jusqu'au bâtiment relié au réseau le plus proche
    /// (Mother, Chambre, Capsule, robinet, réservoir) pour l'y déverser
    /// directement.
    /// </summary>
    public class WorkGiver_FeedFuelToNetwork : WorkGiver_Scanner
    {
        // Tous les bâtiments qui portent un CompPipeConnector — alimenter
        // le réseau depuis n'importe lequel a le même effet, ils partagent
        // le même PipeNet.
        private static readonly string[] ConnectorDefNames =
        {
            "PM_Mother", "PM_CreationChamber", "PM_ConversionPod", "PM_BloodTap", "PM_BloodReservoir"
        };

        public override ThingRequest PotentialWorkThingRequest =>
            ThingRequest.ForDef(DefDatabase<ThingDef>.GetNamedSilentFail("PM_RedLiquidResource"));

        public override PathEndMode PathEndMode => PathEndMode.ClosestTouch;

        public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            if (t == null || !t.Spawned || t.stackCount <= 0 || t.IsForbidden(pawn)) return false;
            if (!pawn.CanReserveAndReach(t, PathEndMode.ClosestTouch, Danger.Some)) return false;
            return FindConnectorFor(pawn) != null;
        }

        public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            ThingWithComps building = FindConnectorFor(pawn);
            if (building == null) return null;

            Job job = JobMaker.MakeJob(
                DefDatabase<JobDef>.GetNamed("PM_FeedFuelToNetwork"),
                t, building);
            job.count = t.stackCount;
            return job;
        }

        private ThingWithComps FindConnectorFor(Pawn pawn)
        {
            if (pawn.Map == null) return null;

            ThingWithComps best = null;
            float bestDist = float.MaxValue;

            for (int d = 0; d < ConnectorDefNames.Length; d++)
            {
                ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(ConnectorDefNames[d]);
                if (def == null) continue;

                List<Thing> buildings = pawn.Map.listerThings.ThingsOfDef(def);
                for (int i = 0; i < buildings.Count; i++)
                {
                    ThingWithComps twc = buildings[i] as ThingWithComps;
                    if (twc == null || !twc.Spawned) continue;

                    // Un réservoir peut refuser d'être rechargé manuellement
                    // (option par défaut désactivée), pour éviter que tout
                    // le carburant vital produit soit immédiatement réabsorbé.
                    if (twc is Building_Reservoir reservoir && !reservoir.acceptManualFeed)
                        continue;

                    if (!pawn.CanReserveAndReach(twc, PathEndMode.Touch, Danger.Some)) continue;

                    float dist = (twc.Position - pawn.Position).LengthHorizontalSquared;
                    if (dist < bestDist)
                    {
                        bestDist = dist;
                        best = twc;
                    }
                }
            }
            return best;
        }
    }
}
