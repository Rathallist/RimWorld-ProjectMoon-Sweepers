using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;
using UnityEngine;

namespace ProjectMoonSweepers
{
    public class CompProperties_CreationChamber : CompProperties_PipeConnector
    {
        public float fuelToProduce = 150f;      // carburant vital total pour 1 Sweeper
        public int ticksToProduce = 120000;     // ~2 jours de jeu
        public float fuelDrawPerTick = 0.00125f; // carburant tiré du réseau par tick

        public CompProperties_CreationChamber()
        {
            this.compClass = typeof(CompCreationChamber);
        }
    }

    /// <summary>
    /// La Chambre de création : machine autonome. Quand activée, elle puise
    /// le Carburant Vital du réseau et produit un Sweeper toute seule, sans
    /// intervention de pawn. La production avance tant qu'il y a du carburant
    /// dans le réseau ET que la Chambre est physiquement liée (adjacente,
    /// dans la limite de capacité) à une Mother active — voir CompMotherLink.
    ///
    /// Anciennement CompMother : la logique de production n'a pas changé,
    /// seule la condition de liaison à la Mother a été ajoutée.
    /// </summary>
    public class CompCreationChamber : CompPipeConnector
    {
        private bool producing = false;
        private float progress = 0f;       // 0..1
        private float fuelAccumulated = 0f;

        public CompProperties_CreationChamber Props => (CompProperties_CreationChamber)props;
        public bool IsProducing => producing;
        public float Progress => progress;

        private CompMotherLink link;

        /// <summary>True si cette Chambre est reliée (adjacence, dans la capacité) à une Mother active.</summary>
        public bool IsLinked => link != null && link.IsActive;

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            link = parent.GetComp<CompMotherLink>();
        }

        // === MODULES (facilities adjacentes) ===

        /// <summary>Compte les modules d'un type donné liés à la Chambre (max 2).</summary>
        private int CountModules(string moduleDefName)
        {
            CompAffectedByFacilities affected = parent.GetComp<CompAffectedByFacilities>();
            if (affected == null) return 0;

            int count = 0;
            foreach (Thing facility in affected.LinkedFacilitiesListForReading)
            {
                if (facility?.def?.defName == moduleDefName)
                    count++;
            }
            return Mathf.Min(count, 2);
        }

        private int GestationModules   => CountModules("PM_Module_Gestation");
        private int MultiplicationModules => CountModules("PM_Module_Multiplication");
        private int EnhancementModules => CountModules("PM_Module_Enhancement");

        /// <summary>
        /// Carburant requis par cycle, réduit par les modules de gestation
        /// (chaque module -20%, soit jusqu'à -60% avec 3 modules).
        /// </summary>
        private float EffectiveFuelToProduce
        {
            get
            {
                float factor = 1f - 0.2f * GestationModules;
                return Props.fuelToProduce * Mathf.Max(0.1f, factor);
            }
        }

        /// <summary>Nombre de Sweepers produits par cycle (1 + modules multiplication).</summary>
        private int SweepersPerCycle => 1 + MultiplicationModules;

        public override void CompTick()
        {
            base.CompTick();
            if (!producing) return;
            if (!IsLinked) return; // Pas de progression tant que non liée à une Mother active

            // Tire du carburant du réseau
            float drawn = pipeNet?.DrawLiquid(Props.fuelDrawPerTick) ?? 0f;
            fuelAccumulated += drawn;

            // La progression avance proportionnellement au carburant accumulé
            progress = Mathf.Clamp01(fuelAccumulated / EffectiveFuelToProduce);

            if (progress >= 1f)
            {
                int count = SweepersPerCycle;
                for (int i = 0; i < count; i++)
                {
                    SpawnSweeper();
                }
                producing = false;
                progress = 0f;
                fuelAccumulated = 0f;
            }
        }

        /// <summary>
        /// Assigne une backstory à un Pawn_StoryTracker en tentant d'abord la
        /// propriété (nom majuscule), puis le champ (nom minuscule), via Traverse.
        /// Robuste face aux variations de nommage entre versions.
        /// </summary>
        private static void SetStoryField(Pawn_StoryTracker story, string propName,
            string fieldName, BackstoryDef value)
        {
            // Tente la propriété (ex: Childhood).
            Traverse prop = Traverse.Create(story).Property(propName);
            if (prop.PropertyExists())
            {
                prop.SetValue(value);
                Log.Message($"[ProjectMoon Sweepers] Backstory assignée via propriété {propName} = {value.defName}");
                return;
            }
            // Sinon, tente le champ (ex: childhood).
            Traverse field = Traverse.Create(story).Field(fieldName);
            if (field.FieldExists())
            {
                field.SetValue(value);
                Log.Message($"[ProjectMoon Sweepers] Backstory assignée via champ {fieldName} = {value.defName}");
                return;
            }
            Log.Warning($"[ProjectMoon Sweepers] Ni propriété '{propName}' ni champ '{fieldName}' trouvés sur Pawn_StoryTracker.");
        }

        private void SpawnSweeper()
        {
            Building building = parent as Building;
            if (building == null || !building.Spawned) return;

            // Génère un nouveau Sweeper (xénotype PM_Sweeper) dans la faction du joueur
            XenotypeDef sweeperXeno = DefDatabase<XenotypeDef>.GetNamedSilentFail("PM_Sweeper");
            PawnGenerationRequest request = new PawnGenerationRequest(
                PawnKindDefOf.Colonist,
                Faction.OfPlayer,
                PawnGenerationContext.NonPlayer,
                forceGenerateNewPawn: true,
                canGeneratePawnRelations: false,
                allowFood: false,
                forcedXenotype: sweeperXeno,
                developmentalStages: DevelopmentalStage.Adult);

            Pawn newSweeper = PawnGenerator.GeneratePawn(request);

            // Garde-fou : canGeneratePawnRelations=false ci-dessus devrait
            // déjà l'empêcher, mais on nettoie explicitement par sécurité —
            // un Sweeper produit ne doit jamais avoir de relation parent/
            // enfant/partenaire/etc.
            ProjectMoonSweepers.GameComponent_SweeperBonds.StripAllRelations(newSweeper);

            // Backstories fixes des Sweepers issus de la Chambre (enfance + adulte).
            // Le nom du champ/propriété varie (Childhood/childhood) selon la
            // version ; on tente les deux via Traverse pour être robuste.
            try
            {
                BackstoryDef childBg = DefDatabase<BackstoryDef>.GetNamedSilentFail("PM_Backstory_SweeperChild");
                BackstoryDef adultBg = DefDatabase<BackstoryDef>.GetNamedSilentFail("PM_Backstory_SweeperAdult");
                if (childBg == null || adultBg == null)
                {
                    Log.Warning($"[ProjectMoon Sweepers] BackstoryDef introuvable(s) : child={childBg?.defName ?? "NULL"}, adult={adultBg?.defName ?? "NULL"}");
                }
                if (newSweeper.story != null)
                {
                    if (childBg != null)
                        SetStoryField(newSweeper.story, "Childhood", "childhood", childBg);
                    if (adultBg != null)
                        SetStoryField(newSweeper.story, "Adulthood", "adulthood", adultBg);
                    newSweeper.Notify_DisabledWorkTypesChanged();
                }
            }
            catch (System.Exception e)
            {
                Log.Warning("[ProjectMoon Sweepers] Impossible d'assigner les backstories du Sweeper : " + e.Message);
            }

            // Le Sweeper produit hérite de l'idéologie primaire de la colonie.
            if (ModsConfig.IdeologyActive && newSweeper.ideo != null)
            {
                Ideo colonyIdeo = Faction.OfPlayer?.ideos?.PrimaryIdeo;
                if (colonyIdeo != null)
                {
                    newSweeper.ideo.SetIdeo(colonyIdeo);
                }
            }

            // Modules d'amélioration : +2 par module à chaque compétence (max +6).
            int enhance = EnhancementModules;
            if (enhance > 0 && newSweeper.skills != null)
            {
                int bonus = 2 * enhance;
                foreach (SkillRecord skill in newSweeper.skills.skills)
                {
                    if (skill == null || skill.TotallyDisabled) continue;
                    skill.Level = Mathf.Clamp(skill.Level + bonus, 0, 20);
                }
            }

            IntVec3 spawnCell = building.InteractionCell.IsValid
                ? building.InteractionCell
                : building.Position;
            GenSpawn.Spawn(newSweeper, spawnCell, building.Map);

            Messages.Message(
                "PM_Chamber_Produced".Translate(newSweeper.LabelShort),
                newSweeper, MessageTypeDefOf.PositiveEvent);
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo g in base.CompGetGizmosExtra()) yield return g;

            if (!producing)
            {
                yield return new Command_Action
                {
                    defaultLabel = "PM_Chamber_Produce".Translate(),
                    defaultDesc = "PM_Chamber_ProduceDesc".Translate(Props.fuelToProduce),
                    icon = ContentFinder<Texture2D>.Get("UI/Commands/PM_ProduceSweeper", false)
                           ?? BaseContent.BadTex,
                    action = () =>
                    {
                        if (!IsLinked)
                        {
                            Messages.Message(
                                "PM_Chamber_NotLinked".Translate(),
                                parent, MessageTypeDefOf.RejectInput, historical: false);
                            return;
                        }
                        producing = true;
                    }
                };
            }
            else
            {
                yield return new Command_Action
                {
                    defaultLabel = "PM_Chamber_Cancel".Translate(),
                    defaultDesc = "PM_Chamber_CancelDesc".Translate(Mathf.RoundToInt(progress * 100f)),
                    icon = ContentFinder<Texture2D>.Get("UI/Commands/PM_CancelProduction", false)
                           ?? BaseContent.BadTex,
                    action = () =>
                    {
                        producing = false;
                        progress = 0f;
                        fuelAccumulated = 0f;
                    }
                };
            }
        }

        public override string CompInspectStringExtra()
        {
            string netInfo = pipeNet != null
                ? "PM_Network_FuelStored".Translate(Mathf.FloorToInt(pipeNet.TotalStored))
                : "PM_Network_NotConnected".Translate();

            string linkInfo = IsLinked ? "PM_Network_LinkedToMother".Translate() : "PM_Chamber_NotLinkedStatus".Translate();

            // Indicateurs chiffrés des effets cumulés des modules.
            int g = GestationModules, m = MultiplicationModules, e = EnhancementModules;

            int speedPct = Mathf.RoundToInt(100f * (Props.fuelToProduce / EffectiveFuelToProduce));
            int statBonus = 2 * e;

            string indicators =
                $"\n{"PM_Chamber_SpeedIndicator".Translate(speedPct, g)}"
              + $"\n{"PM_Chamber_MultiplicationIndicator".Translate(SweepersPerCycle, m)}"
              + $"\n{"PM_Chamber_EnhancementIndicator".Translate(statBonus, e)}";

            string status = producing
                ? "PM_Chamber_Producing".Translate(Mathf.RoundToInt(progress * 100f))
                : "PM_Chamber_Idle".Translate();

            return $"{status}\n{linkInfo}{indicators}\n{netInfo}";
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref producing, "producing", false);
            Scribe_Values.Look(ref progress, "progress", 0f);
            Scribe_Values.Look(ref fuelAccumulated, "fuelAccumulated", 0f);
        }
    }
}
