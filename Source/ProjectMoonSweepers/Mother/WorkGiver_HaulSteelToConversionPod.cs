using RimWorld;
using Verse;
using Verse.AI;

namespace ProjectMoonSweepers
{
    /// <summary>
    /// Donne aux colons/Sweepers le travail d'apporter l'acier requis à une
    /// Capsule de conversion occupée qui n'a pas encore reçu tout son acier.
    /// </summary>
    public class WorkGiver_HaulSteelToConversionPod : WorkGiver_Scanner
    {
        public override ThingRequest PotentialWorkThingRequest =>
            ThingRequest.ForDef(DefDatabase<ThingDef>.GetNamedSilentFail("PM_ConversionPod"));

        public override PathEndMode PathEndMode => PathEndMode.Touch;

        public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            Building_ConversionPod pod = t as Building_ConversionPod;
            if (pod == null || !pod.Spawned || !pod.HasContents) return false;
            if (!pawn.CanReserve(pod, 1, -1, null, forced)) return false; // déjà pris par un autre pawn

            CompConversionPod comp = pod.GetComp<CompConversionPod>();
            if (comp == null || !comp.IsLinked || comp.SteelPaid) return false;

            return FindSteelFor(pawn, comp.SteelStillNeeded) != null;
        }

        public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            Building_ConversionPod pod = (Building_ConversionPod)t;
            CompConversionPod comp = pod.GetComp<CompConversionPod>();
            if (comp == null) return null;

            Thing steel = FindSteelFor(pawn, comp.SteelStillNeeded);
            if (steel == null) return null;

            Job job = JobMaker.MakeJob(
                DefDatabase<JobDef>.GetNamed("PM_HaulSteelToConversionPod"),
                steel, pod);
            job.count = System.Math.Min(steel.stackCount, comp.SteelStillNeeded);
            return job;
        }

        private Thing FindSteelFor(Pawn pawn, int amountNeeded)
        {
            if (pawn.Map == null || amountNeeded <= 0) return null;

            Thing best = null;
            float bestDist = float.MaxValue;

            foreach (Thing t in pawn.Map.listerThings.ThingsOfDef(ThingDefOf.Steel))
            {
                if (!t.Spawned || t.stackCount <= 0) continue;
                if (!pawn.CanReserveAndReach(t, PathEndMode.ClosestTouch, Danger.Some))
                    continue;

                float dist = (t.Position - pawn.Position).LengthHorizontalSquared;
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = t;
                }
            }
            return best;
        }
    }
}
