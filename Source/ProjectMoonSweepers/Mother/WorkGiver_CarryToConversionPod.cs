using RimWorld;
using Verse;
using Verse.AI;

namespace ProjectMoonSweepers
{
    /// <summary>
    /// Donne aux colons/Sweepers le travail de transporter un pawn à terre
    /// éligible (selon le filtre de la Capsule) jusqu'à une Capsule de
    /// conversion disponible.
    /// </summary>
    public class WorkGiver_CarryToConversionPod : WorkGiver_Scanner
    {
        public override ThingRequest PotentialWorkThingRequest => ThingRequest.ForGroup(ThingRequestGroup.Pawn);
        public override PathEndMode PathEndMode => PathEndMode.ClosestTouch;

        public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            Pawn patient = t as Pawn;
            if (patient == null || patient == pawn || !patient.Downed || patient.Dead)
                return false;

            if (!pawn.CanReserveAndReach(patient, PathEndMode.Touch, Danger.Some))
                return false;

            return FindPodFor(pawn, patient) != null;
        }

        public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            Pawn patient = (Pawn)t;
            Building_ConversionPod pod = FindPodFor(pawn, patient);
            if (pod == null) return null;

            Job job = JobMaker.MakeJob(
                DefDatabase<JobDef>.GetNamed("PM_CarryToConversionPod"),
                patient, pod);
            job.count = 1; // un pawn n'est pas empilable — évite "Invalid count: -1"
            return job;
        }

        private Building_ConversionPod FindPodFor(Pawn pawn, Pawn patient)
        {
            if (pawn.Map == null) return null;

            Building_ConversionPod best = null;
            float bestDist = float.MaxValue;

            foreach (Thing t in pawn.Map.listerThings.ThingsOfDef(
                DefDatabase<ThingDef>.GetNamedSilentFail("PM_ConversionPod")))
            {
                Building_ConversionPod pod = t as Building_ConversionPod;
                if (pod == null || !pod.Spawned) continue;
                if (!pod.CanAcceptPawn(patient)) continue;
                if (!pawn.CanReserveAndReach(pod, PathEndMode.InteractionCell, Danger.Some))
                    continue;

                float dist = (pod.Position - pawn.Position).LengthHorizontalSquared;
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = pod;
                }
            }
            return best;
        }
    }
}
