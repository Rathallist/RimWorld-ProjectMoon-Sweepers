using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace ProjectMoonSweepers
{
    /// <summary>
    /// Un pawn transporte un stack de Carburant Vital (objet, TargetA)
    /// jusqu'à un bâtiment relié au réseau (Mother, Chambre, Capsule,
    /// robinet, réservoir — TargetB) et l'y déverse directement, augmentant
    /// le stock du réseau de pipes partagé (PipeNet.AddLiquid).
    /// </summary>
    public class JobDriver_FeedFuelToNetwork : JobDriver
    {
        private const TargetIndex ItemInd = TargetIndex.A;
        private const TargetIndex BuildingInd = TargetIndex.B;

        private Thing Item => job.GetTarget(ItemInd).Thing;
        private ThingWithComps TargetBuilding => (ThingWithComps)job.GetTarget(BuildingInd).Thing;

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return pawn.Reserve(Item, job, 1, job.count, null, errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDestroyedNullOrForbidden(ItemInd);
            this.FailOnDestroyedNullOrForbidden(BuildingInd);

            yield return Toils_Goto.GotoThing(ItemInd, PathEndMode.ClosestTouch)
                .FailOnDespawnedNullOrForbidden(ItemInd);
            yield return Toils_Haul.StartCarryThing(ItemInd);

            yield return Toils_Goto.GotoThing(BuildingInd, PathEndMode.Touch)
                .FailOnDespawnedNullOrForbidden(BuildingInd);

            Toil deposit = new Toil();
            deposit.initAction = () =>
            {
                CompPipeConnector conn = TargetBuilding.GetComp<CompPipeConnector>();
                Thing carried = pawn.carryTracker?.CarriedThing;
                int amount = carried?.stackCount ?? 0;

                if (conn?.pipeNet != null && amount > 0)
                {
                    conn.pipeNet.AddLiquid(amount);
                    Messages.Message(
                        "PM_Network_FuelFed".Translate(amount),
                        TargetBuilding, MessageTypeDefOf.PositiveEvent);
                }

                carried?.Destroy();
            };
            deposit.defaultCompleteMode = ToilCompleteMode.Instant;
            yield return deposit;
        }
    }
}
