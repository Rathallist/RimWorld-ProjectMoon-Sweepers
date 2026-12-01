using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace ProjectMoonSweepers
{
    /// <summary>
    /// Un pawn transporte de l'acier (TargetA) jusqu'à une Capsule de
    /// conversion occupée (TargetB), travaille brièvement dessus pour
    /// l'installer, puis le livre — la conversion ne peut progresser tant
    /// que tout l'acier requis n'a pas été livré ainsi (voir CompConversionPod).
    /// </summary>
    public class JobDriver_HaulSteelToConversionPod : JobDriver
    {
        private const TargetIndex SteelInd = TargetIndex.A;
        private const TargetIndex PodInd = TargetIndex.B;
        private const int WorkTicks = 180; // "travaille rapidement dessus"

        private Thing Steel => job.GetTarget(SteelInd).Thing;
        private Building_ConversionPod Pod => (Building_ConversionPod)job.GetTarget(PodInd).Thing;

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            if (!pawn.Reserve(Steel, job, 1, job.count, null, errorOnFailed))
                return false;
            if (!pawn.Reserve(Pod, job, 1, -1, null, errorOnFailed))
                return false;
            return true;
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDestroyedNullOrForbidden(SteelInd);
            this.FailOnDestroyedNullOrForbidden(PodInd);
            this.FailOn(() => Pod.GetComp<CompConversionPod>()?.SteelPaid == true);
            this.FailOn(() => !Pod.HasContents);

            yield return Toils_Goto.GotoThing(SteelInd, PathEndMode.ClosestTouch)
                .FailOnDespawnedNullOrForbidden(SteelInd);
            yield return Toils_Haul.StartCarryThing(SteelInd);

            yield return Toils_Goto.GotoThing(PodInd, PathEndMode.InteractionCell)
                .FailOnDespawnedNullOrForbidden(PodInd);

            Toil work = Toils_General.Wait(WorkTicks);
            work.WithProgressBarToilDelay(PodInd);
            work.FailOnDespawnedNullOrForbidden(PodInd);
            yield return work;

            Toil deliver = new Toil();
            deliver.initAction = () =>
            {
                CompConversionPod comp = Pod.GetComp<CompConversionPod>();
                Thing carried = pawn.carryTracker?.CarriedThing;
                int amount = carried?.stackCount ?? 0;

                if (comp != null && amount > 0)
                {
                    comp.DeliverSteel(amount);
                }

                carried?.Destroy();

                Messages.Message(
                    "PM_ConversionPod_SteelDelivered".Translate(pawn.LabelShort, amount),
                    Pod, MessageTypeDefOf.NeutralEvent);
            };
            deliver.defaultCompleteMode = ToilCompleteMode.Instant;
            yield return deliver;
        }
    }
}
