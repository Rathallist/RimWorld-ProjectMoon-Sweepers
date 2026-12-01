using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace ProjectMoonSweepers
{
    /// <summary>
    /// Un pawn transporte un pawn à terre (TargetA) jusqu'à une Capsule de
    /// conversion (TargetB) et l'y dépose. Calqué sur le patron vanilla de
    /// transport de pawn (portage façon lit/casket cryogénique).
    /// </summary>
    public class JobDriver_CarryToConversionPod : JobDriver
    {
        private const TargetIndex PatientInd = TargetIndex.A;
        private const TargetIndex PodInd = TargetIndex.B;

        private Pawn Patient => (Pawn)job.GetTarget(PatientInd).Thing;
        private Building_ConversionPod Pod => (Building_ConversionPod)job.GetTarget(PodInd).Thing;

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            if (!pawn.Reserve(Patient, job, 1, -1, null, errorOnFailed))
                return false;
            if (!pawn.Reserve(Pod, job, 1, -1, null, errorOnFailed))
                return false;
            return true;
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDestroyedNullOrForbidden(PatientInd);
            this.FailOnDestroyedNullOrForbidden(PodInd);
            this.FailOn(() => !Pod.CanAcceptPawn(Patient) && Pod.ContainedPawn != Patient);

            yield return Toils_Goto.GotoThing(PatientInd, PathEndMode.Touch)
                .FailOnDespawnedNullOrForbidden(PatientInd);

            yield return Toils_Haul.StartCarryThing(PatientInd);

            yield return Toils_Goto.GotoThing(PodInd, PathEndMode.InteractionCell)
                .FailOnDespawnedNullOrForbidden(PodInd);

            Toil deposit = new Toil();
            deposit.initAction = () =>
            {
                if (Pod.TryAcceptPawn(Patient))
                {
                    Messages.Message(
                        "PM_ConversionPod_PawnDeposited".Translate(Patient.LabelShort),
                        Pod, MessageTypeDefOf.NeutralEvent);
                }
            };
            deposit.defaultCompleteMode = ToilCompleteMode.Instant;
            yield return deposit;
        }
    }
}
