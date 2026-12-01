using System.Collections.Generic;
using System.Linq;
using Verse;

namespace ProjectMoonSweepers
{
    /// <summary>
    /// Groupe de bâtiments Mother/Chambre/Capsule physiquement contigus
    /// (cellules adjacentes, comme un réseau de tuyaux). Contient au plus
    /// un Core (Mother). La capacité de structures actives dépend du niveau
    /// du Core ; les structures au-delà de la capacité sont "posées mais
    /// non liées" — cas non supporté officiellement : plusieurs Cores dans
    /// un même groupe contigu (chacun revendique alors tout le groupe,
    /// comportement indéfini, à éviter côté joueur).
    /// </summary>
    public class MotherNetwork
    {
        public Map map;
        public List<CompMotherLink> members = new List<CompMotherLink>();

        // Ordre de découverte en largeur depuis le Core — sert à déterminer
        // quelles structures sont actives dans la limite de la capacité.
        private List<CompMotherLink> bfsOrderFromCore = new List<CompMotherLink>();

        public CompMotherLink Core => members.FirstOrDefault(m => m.Kind == MotherLinkKind.Core);

        public CompMotherCore CoreComp => (Core?.parent as ThingWithComps)?.GetComp<CompMotherCore>();

        public void SetBfsOrder(List<CompMotherLink> order)
        {
            bfsOrderFromCore = order;
        }

        /// <summary>
        /// True si ce membre est dans la limite de capacité actuelle du Core.
        /// Le Core lui-même est toujours actif. Sans Core dans le groupe,
        /// rien n'est actif (Chambre/Capsule isolées ne fonctionnent pas).
        /// </summary>
        public bool IsActive(CompMotherLink link)
        {
            if (link.Kind == MotherLinkKind.Core) return true;

            CompMotherCore core = CoreComp;
            if (core == null) return false;

            int capacity = core.Capacity;
            int rank = 0;
            foreach (CompMotherLink m in bfsOrderFromCore)
            {
                if (m.Kind == MotherLinkKind.Core) continue;
                if (m == link) return rank < capacity;
                rank++;
            }
            return false;
        }

        public IEnumerable<CompMotherLink> ActiveChambersAndPods()
        {
            foreach (CompMotherLink m in members)
            {
                if (m.Kind != MotherLinkKind.Core && IsActive(m))
                    yield return m;
            }
        }
    }
}
