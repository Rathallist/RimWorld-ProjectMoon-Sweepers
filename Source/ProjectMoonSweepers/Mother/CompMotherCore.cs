using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace ProjectMoonSweepers
{
    public class CompProperties_MotherCore : CompProperties_PipeConnector
    {
        // Consommation passive d'entretien, par niveau, en Carburant Vital / jour.
        // Niveau 1 = passiveFuelPerDayBase, niveau 2 = x2, etc.
        public float passiveFuelPerDayBase = 2f;

        // Capacité de structures actives (Chambres + Capsules) = capacityBase + niveau.
        public int capacityBase = 1;

        // Coût et durée de l'amélioration vers le niveau suivant.
        // Coût réel = upgradeFuelCostBase * niveau_cible.
        public float upgradeFuelCostBase = 300f;
        public int upgradeTicksBase = 60000; // ~1 jour au niveau 1

        // Durée pendant laquelle la Mother ne peut pas "hurler" (malus de
        // moral + éligibilité au sacrifice suspendus) après qu'un Sweeper
        // se soit sacrifié pour elle — même si le carburant retombe à zéro
        // entre-temps. Laisse un répit à la colonie.
        public int sacrificeCooldownTicks = 60000; // ~1 jour

        public CompProperties_MotherCore()
        {
            this.compClass = typeof(CompMotherCore);
        }
    }

    /// <summary>
    /// Comp du Core de la Mother : gère le niveau, la capacité de structures
    /// liées (Chambres/Capsules), la consommation passive de Carburant Vital
    /// (qui augmente avec le niveau), l'état de famine, et l'amélioration
    /// (upgrade) qui augmente le niveau.
    /// </summary>
    public class CompMotherCore : CompPipeConnector
    {
        private int level = 1;
        private bool starving = false;      // état physique brut (carburant manquant)
        private int cooldownUntilTick = -1;  // grâce post-sacrifice
        private int spawnGraceUntilTick = -1; // grâce au spawn/chargement (détection réseau)
        private bool upgrading = false;
        private float upgradeProgress = 0f; // 0..1
        private float upgradeFuelAccumulated = 0f;
        private int upgradeTicksElapsed = 0;

        // Délai avant d'évaluer l'état de famine après spawn/chargement,
        // le temps que MotherStructureManager/PipeNetManager détectent le réseau.
        private const int SpawnGraceTicks = 300; // ~5 secondes

        public CompProperties_MotherCore Props => (CompProperties_MotherCore)props;

        public int Level => level;
        public int Capacity => Props.capacityBase + level;

        /// <summary>
        /// État "effectif" de famine — carburant manquant ET hors période de
        /// grâce post-sacrifice. C'est celui qui compte pour le malus de
        /// moral colonie-entière et l'éligibilité au sacrifice suivant.
        /// </summary>
        public bool IsStarving => starving && Find.TickManager.TicksGame >= cooldownUntilTick;

        public bool IsInSacrificeCooldown => Find.TickManager.TicksGame < cooldownUntilTick;
        public bool IsUpgrading => upgrading;
        public float UpgradeProgress => upgradeProgress;

        private float PassiveFuelPerTick => (Props.passiveFuelPerDayBase * level) / 60000f;
        private float UpgradeFuelCost => Props.upgradeFuelCostBase * (level + 1);
        private int UpgradeTicksNeeded => Props.upgradeTicksBase * (level + 1);

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            GameComponent_MotherNetwork.Instance?.Register(this);

            // Laisse au réseau de tuyaux le temps d'être détecté/fusionné
            // avant d'évaluer l'état de famine — sinon, au placement ou au
            // chargement d'une sauvegarde, la Mother "hurle" un instant même
            // si elle est en réalité bien reliée, avant que le second
            // message ("plus faim") ne vienne aussitôt le contredire.
            spawnGraceUntilTick = Find.TickManager.TicksGame + SpawnGraceTicks;
        }

        public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
        {
            GameComponent_MotherNetwork.Instance?.Deregister(this);
            base.PostDeSpawn(map, mode);
        }

        public override void CompTick()
        {
            base.CompTick();

            // Pendant la période de grâce au spawn/chargement, on tire bien
            // du réseau si possible (pour ne pas fausser le budget de
            // carburant), mais on n'évalue ni ne signale l'état de famine —
            // le réseau n'a peut-être pas encore fini de se détecter.
            bool inSpawnGrace = Find.TickManager.TicksGame < spawnGraceUntilTick;

            // Consommation passive d'entretien — s'applique toujours, que la
            // Mother produise ou non.
            float needed = PassiveFuelPerTick;
            float drawn = pipeNet?.DrawLiquid(needed) ?? 0f;

            if (inSpawnGrace) return;

            bool wasEffectiveStarving = IsStarving;
            starving = drawn < needed * 0.999f;
            bool nowEffectiveStarving = IsStarving;

            if (nowEffectiveStarving && !wasEffectiveStarving)
            {
                Messages.Message(
                    "PM_Mother_Starving_Cry".Translate(parent.LabelShort),
                    parent, MessageTypeDefOf.ThreatBig, historical: false);
            }
            else if (!nowEffectiveStarving && wasEffectiveStarving)
            {
                Messages.Message(
                    "PM_Mother_Starving_Resolved".Translate(parent.LabelShort),
                    parent, MessageTypeDefOf.PositiveEvent, historical: false);
            }

            // Amélioration en cours : tire du carburant supplémentaire.
            if (upgrading)
            {
                float upgradeDraw = pipeNet?.DrawLiquid(UpgradeFuelCost / UpgradeTicksNeeded) ?? 0f;
                upgradeFuelAccumulated += upgradeDraw;
                upgradeTicksElapsed++;

                float fuelProgress = Mathf.Clamp01(upgradeFuelAccumulated / UpgradeFuelCost);
                float timeProgress = Mathf.Clamp01((float)upgradeTicksElapsed / UpgradeTicksNeeded);
                upgradeProgress = Mathf.Min(fuelProgress, timeProgress);

                if (upgradeProgress >= 1f)
                {
                    level++;
                    upgrading = false;
                    upgradeProgress = 0f;
                    upgradeFuelAccumulated = 0f;
                    upgradeTicksElapsed = 0;

                    Messages.Message(
                        "PM_Mother_LeveledUp".Translate(parent.LabelShort, level),
                        parent, MessageTypeDefOf.PositiveEvent, historical: true);
                }
            }
        }

        /// <summary>
        /// Injecte directement du Carburant Vital dans le réseau de cette
        /// Mother — utilisé par le sacrifice d'un Sweeper (crise mentale).
        /// </summary>
        public float EmergencyRefuel(float amount)
        {
            if (pipeNet == null) return 0f;
            float surplus = pipeNet.AddLiquid(amount);
            return amount - surplus;
        }

        /// <summary>
        /// Démarre la période de grâce post-sacrifice : la Mother ne pourra
        /// pas redevenir "effectivement affamée" (malus de moral, éligibilité
        /// à un nouveau sacrifice) avant sacrificeCooldownTicks, même si le
        /// carburant retombe à zéro entre-temps.
        /// </summary>
        public void NotifySacrificeMade()
        {
            cooldownUntilTick = Find.TickManager.TicksGame + Props.sacrificeCooldownTicks;
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo g in base.CompGetGizmosExtra()) yield return g;

            if (!upgrading)
            {
                yield return new Command_Action
                {
                    defaultLabel = "PM_Mother_Upgrade".Translate(level + 1),
                    defaultDesc = "PM_Mother_UpgradeDesc".Translate(
                        Mathf.RoundToInt(UpgradeFuelCost), Capacity + 1),
                    icon = ContentFinder<Texture2D>.Get("UI/Commands/PM_ProduceSweeper", false)
                           ?? BaseContent.BadTex,
                    action = () => { upgrading = true; }
                };
            }
            else
            {
                yield return new Command_Action
                {
                    defaultLabel = "PM_Mother_CancelUpgrade".Translate(),
                    defaultDesc = "PM_Mother_CancelUpgradeDesc".Translate(
                        Mathf.RoundToInt(upgradeProgress * 100f)),
                    icon = ContentFinder<Texture2D>.Get("UI/Commands/PM_CancelProduction", false)
                           ?? BaseContent.BadTex,
                    action = () =>
                    {
                        upgrading = false;
                        upgradeProgress = 0f;
                        upgradeFuelAccumulated = 0f;
                        upgradeTicksElapsed = 0;
                    }
                };
            }
        }

        public override string CompInspectStringExtra()
        {
            CompMotherLink link = parent.GetComp<CompMotherLink>();
            int activeCount = 0, totalCount = 0;
            if (link?.network != null)
            {
                foreach (CompMotherLink m in link.network.members)
                {
                    if (m.Kind == MotherLinkKind.Core) continue;
                    totalCount++;
                    if (link.network.IsActive(m)) activeCount++;
                }
            }

            string s = "PM_Mother_Level".Translate(level)
                + $"\n{"PM_Mother_Capacity".Translate(activeCount, Capacity, totalCount)}";

            if (starving && !IsStarving)
                s += $"\n{"PM_Mother_CooldownStatus".Translate()}";
            else if (starving)
                s += $"\n{"PM_Mother_StarvingStatus".Translate()}";

            if (upgrading)
                s += $"\n{"PM_Mother_UpgradingStatus".Translate(Mathf.RoundToInt(upgradeProgress * 100f))}";

            return s;
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref level, "PM_motherLevel", 1);
            Scribe_Values.Look(ref starving, "PM_motherStarving", false);
            Scribe_Values.Look(ref cooldownUntilTick, "PM_motherCooldownUntilTick", -1);
            Scribe_Values.Look(ref upgrading, "PM_motherUpgrading", false);
            Scribe_Values.Look(ref upgradeProgress, "PM_motherUpgradeProgress", 0f);
            Scribe_Values.Look(ref upgradeFuelAccumulated, "PM_motherUpgradeFuelAcc", 0f);
            Scribe_Values.Look(ref upgradeTicksElapsed, "PM_motherUpgradeTicks", 0);
        }
    }
}
