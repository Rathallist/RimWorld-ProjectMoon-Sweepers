using System.Collections.Generic;
using Verse;
using Verse.AI;

namespace ProjectMoonSweepers
{
    public static class MotherSacrificeUtils
    {
        /// <summary>Quantité de Carburant Vital rendue à la Mother lors d'un sacrifice.</summary>
        public const float SacrificeFuelAmount = 100f;

        /// <summary>
        /// Cherche la Mother la plus proche, sur la carte du pawn, physiquement
        /// atteignable à pied. Ne filtre pas sur l'état de famine : le pawn
        /// ravitaille la première Mother accessible.
        /// </summary>
        public static CompMotherCore FindReachableMotherCore(Pawn pawn)
        {
            GameComponent_MotherNetwork net = GameComponent_MotherNetwork.Instance;
            if (net == null || pawn?.Map == null) return null;

            CompMotherCore best = null;
            float bestDist = float.MaxValue;

            foreach (CompMotherCore core in AllCoresOnMap(net, pawn.Map))
            {
                Building b = core.parent as Building;
                if (b == null || !b.Spawned) continue;

                if (!pawn.CanReach(b, PathEndMode.Touch, Danger.Some))
                    continue;

                float dist = (b.Position - pawn.Position).LengthHorizontalSquared;
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = core;
                }
            }
            return best;
        }

        private static IEnumerable<CompMotherCore> AllCoresOnMap(GameComponent_MotherNetwork net, Map map)
        {
            // GameComponent_MotherNetwork n'expose pas directement la liste
            // (encapsulation) — on retombe sur un balayage de la carte, peu
            // coûteux car il n'y a jamais beaucoup de Mothers.
            List<Thing> things = map.listerThings.AllThings;
            for (int i = 0; i < things.Count; i++)
            {
                ThingWithComps twc = things[i] as ThingWithComps;
                if (twc == null) continue;
                CompMotherCore core = twc.GetComp<CompMotherCore>();
                if (core != null) yield return core;
            }
        }
    }
}
