using System.Collections.Generic;
using Verse;

namespace ProjectMoonSweepers
{
    /// <summary>
    /// Gère la reconstruction des structures Mother (Core + Chambres +
    /// Capsules physiquement contiguës) sur une map. Calqué sur
    /// PipeNetManager : flood-fill sur les cellules adjacentes, reconstruit
    /// de façon throttlée quand un bâtiment lié apparaît/disparaît.
    /// </summary>
    public class MotherStructureManager : MapComponent
    {
        private List<MotherNetwork> networks = new List<MotherNetwork>();
        private bool dirty = true;

        public MotherStructureManager(Map map) : base(map) { }

        public void NotifyLinkSpawned(CompMotherLink c) { dirty = true; }
        public void NotifyLinkDespawned(CompMotherLink c) { dirty = true; }

        public override void MapComponentTick()
        {
            base.MapComponentTick();
            if (dirty && Find.TickManager.TicksGame % 60 == 0)
            {
                RebuildNetworks();
                dirty = false;
            }
        }

        private List<CompMotherLink> AllLinks()
        {
            List<CompMotherLink> result = new List<CompMotherLink>();
            List<Thing> things = map.listerThings.AllThings;
            for (int i = 0; i < things.Count; i++)
            {
                ThingWithComps twc = things[i] as ThingWithComps;
                if (twc == null) continue;
                CompMotherLink c = twc.GetComp<CompMotherLink>();
                if (c != null) result.Add(c);
            }
            return result;
        }

        private void RebuildNetworks()
        {
            networks.Clear();
            List<CompMotherLink> all = AllLinks();
            HashSet<CompMotherLink> visited = new HashSet<CompMotherLink>();

            foreach (CompMotherLink start in all)
            {
                if (visited.Contains(start)) continue;

                MotherNetwork net = new MotherNetwork { map = map };
                List<CompMotherLink> bfsOrder = new List<CompMotherLink>();

                // On démarre le BFS depuis le Core s'il y en a un dans ce
                // groupe (on doit d'abord trouver tout le groupe pour le
                // savoir — on fait donc un premier passage neutre, puis on
                // relance depuis le Core trouvé pour avoir le bon ordre de
                // distance).
                List<CompMotherLink> group = FloodFillGroup(start, all, visited);
                net.members = group;

                CompMotherLink core = null;
                foreach (CompMotherLink m in group)
                    if (m.Kind == MotherLinkKind.Core) { core = m; break; }

                if (core != null)
                {
                    bfsOrder = BfsFrom(core, group);
                }

                net.SetBfsOrder(bfsOrder);

                foreach (CompMotherLink m in group)
                    m.network = net;

                networks.Add(net);
            }
        }

        /// <summary>Récupère tout le groupe contigu contenant start (sans se soucier de l'ordre).</summary>
        private List<CompMotherLink> FloodFillGroup(CompMotherLink start, List<CompMotherLink> all, HashSet<CompMotherLink> visited)
        {
            List<CompMotherLink> group = new List<CompMotherLink>();
            Queue<CompMotherLink> queue = new Queue<CompMotherLink>();
            queue.Enqueue(start);
            visited.Add(start);

            while (queue.Count > 0)
            {
                CompMotherLink cur = queue.Dequeue();
                group.Add(cur);

                foreach (CompMotherLink neighbor in FindAdjacentLinks(cur, all))
                {
                    if (!visited.Contains(neighbor))
                    {
                        visited.Add(neighbor);
                        queue.Enqueue(neighbor);
                    }
                }
            }
            return group;
        }

        /// <summary>BFS depuis le Core, restreint au groupe déjà connu, pour obtenir l'ordre de distance.</summary>
        private List<CompMotherLink> BfsFrom(CompMotherLink core, List<CompMotherLink> group)
        {
            HashSet<CompMotherLink> groupSet = new HashSet<CompMotherLink>(group);
            List<CompMotherLink> order = new List<CompMotherLink>();
            HashSet<CompMotherLink> seen = new HashSet<CompMotherLink> { core };
            Queue<CompMotherLink> queue = new Queue<CompMotherLink>();
            queue.Enqueue(core);

            while (queue.Count > 0)
            {
                CompMotherLink cur = queue.Dequeue();
                order.Add(cur);

                foreach (CompMotherLink neighbor in FindAdjacentLinks(cur, group))
                {
                    if (!seen.Contains(neighbor) && groupSet.Contains(neighbor))
                    {
                        seen.Add(neighbor);
                        queue.Enqueue(neighbor);
                    }
                }
            }
            return order;
        }

        private IEnumerable<CompMotherLink> FindAdjacentLinks(CompMotherLink c, List<CompMotherLink> all)
        {
            Building b = c.parent as Building;
            if (b == null) yield break;

            HashSet<IntVec3> myCells = new HashSet<IntVec3>(b.OccupiedRect().Cells);
            HashSet<IntVec3> adjacentCells = new HashSet<IntVec3>();
            foreach (IntVec3 cell in GenAdj.CellsAdjacentCardinal(b))
                adjacentCells.Add(cell);

            foreach (CompMotherLink other in all)
            {
                if (other == c) continue;
                Building ob = other.parent as Building;
                if (ob == null) continue;

                foreach (IntVec3 ocell in ob.OccupiedRect().Cells)
                {
                    if (adjacentCells.Contains(ocell) || myCells.Contains(ocell))
                    {
                        yield return other;
                        break;
                    }
                }
            }
        }

        public void ForceRebuild() { dirty = true; RebuildNetworks(); dirty = false; }
    }
}
