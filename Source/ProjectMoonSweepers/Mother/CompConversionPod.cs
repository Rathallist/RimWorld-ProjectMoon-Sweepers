using RimWorld;
using UnityEngine;
using Verse;

namespace ProjectMoonSweepers
{
    public class CompProperties_ConversionPod : CompProperties_PipeConnector
    {
        // Grande quantité de Carburant Vital — la conversion d'un pawn
        // entier coûte nettement plus cher qu'un cycle de production normal.
        public float fuelToConvert = 400f;
        public float fuelDrawPerTick = 0.0022f;

        // Coût en acier. Doit être apporté physiquement par un pawn (voir
        // WorkGiver_HaulSteelToConversionPod / JobDriver_HaulSteelToConversionPod)
        // avant que la consommation de carburant ne commence.
        public int steelCost = 120;

        public CompProperties_ConversionPod()
        {
            this.compClass = typeof(CompConversionPod);
        }
    }

    /// <summary>
    /// Gère la progression de conversion d'un pawn déposé dans la Capsule.
    ///
    /// Séquence : (1) un pawn doit apporter et installer l'acier requis
    /// (steelDelivered atteint steelCost) avant que quoi que ce soit ne
    /// commence ; (2) une fois l'acier livré, la Capsule tire une grande
    /// quantité de Carburant Vital du réseau, en continu, jusqu'à
    /// complétion ; les deux nécessitent que la Capsule soit reliée
    /// (adjacence, capacité) à une Mother active — voir CompMotherLink.
    ///
    /// Le pawn contenu ne peut pas mourir pendant le processus (voir
    /// stabilisation ci-dessous + Patch_PreventDeathInConversionPod). Une
    /// éjection avant la fin inflige des séquelles proportionnelles à la
    /// progression (voir EjectWithPenalty). À la fin, le pawn converti est
    /// entièrement soigné (blessures + pensées négatives).
    /// </summary>
    public class CompConversionPod : CompPipeConnector
    {
        private float progress = 0f;
        private float fuelAccumulated = 0f;
        private int steelDelivered = 0;

        // Étapes de gènes progressifs déjà données pendant CETTE conversion.
        private bool suitBoundGiven = false;
        private bool liquidBodyGiven = false;
        private bool nightbornGiven = false;

        private static readonly string ConversionHediffDefName = "PM_ConversionProcess";

        public CompProperties_ConversionPod Props => (CompProperties_ConversionPod)props;
        public float Progress => progress;
        public int SteelDelivered => steelDelivered;
        public int SteelStillNeeded => Mathf.Max(0, Props.steelCost - steelDelivered);
        public bool SteelPaid => steelDelivered >= Props.steelCost;

        private CompMotherLink link;
        private Building_ConversionPod Pod => parent as Building_ConversionPod;

        public bool IsConverting => Pod != null && Pod.HasContents;
        public bool IsLinked => link != null && link.IsActive;

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            link = parent.GetComp<CompMotherLink>();
        }

        /// <summary>Appelé par JobDriver_HaulSteelToConversionPod à la fin de chaque apport.</summary>
        public void DeliverSteel(int amount)
        {
            steelDelivered = Mathf.Min(Props.steelCost, steelDelivered + amount);
        }

        // === MODULE VITESSE (facility adjacente, Gestation uniquement) ===

        /// <summary>Compte les modules de vitesse liés à la Capsule (max 2) — seul type autorisé ici.</summary>
        private int GestationModules
        {
            get
            {
                CompAffectedByFacilities affected = parent.GetComp<CompAffectedByFacilities>();
                if (affected == null) return 0;

                int count = 0;
                foreach (Thing facility in affected.LinkedFacilitiesListForReading)
                {
                    if (facility?.def?.defName == "PM_Module_Gestation")
                        count++;
                }
                return Mathf.Min(count, 2);
            }
        }

        /// <summary>Carburant requis pour convertir, réduit par les modules de vitesse (-20% chacun, max -40%).</summary>
        private float EffectiveFuelToConvert
        {
            get
            {
                float factor = 1f - 0.2f * GestationModules;
                return Props.fuelToConvert * Mathf.Max(0.2f, factor);
            }
        }

        public override void CompTick()
        {
            base.CompTick();
            if (Pod == null || !Pod.HasContents) { ResetProgress(); return; }

            // Stabilisation active : la Capsule empêche le pawn contenu de
            // mourir de ses blessures pendant le processus (un pawn à terre
            // est presque toujours blessé/malade — c'est la condition même
            // pour être down). Indépendant de la liaison à la Mother : la
            // survie du pawn ne doit pas dépendre de la production.
            try
            {
                Pawn contained = Pod.ContainedPawn;
                Hediff bloodLoss = contained.health?.hediffSet?.GetFirstHediffOfDef(HediffDefOf.BloodLoss);
                if (bloodLoss != null) bloodLoss.Severity = 0f;

                if (parent.IsHashIntervalTick(250) && contained.health?.hediffSet != null
                    && contained.health.hediffSet.BleedRateTotal > 0f)
                {
                    TendUtility.DoTend(null, contained, null);
                }

                // La Capsule est high-tech : toute maladie/infection en
                // cours (pas seulement le saignement) est stoppée nette
                // pendant le processus — sa progression est gelée, pas
                // nécessairement guérie tant que la conversion n'est pas
                // terminée (voir HealAllInjuriesAndBadThoughts pour la
                // guérison complète à la fin).
                if (contained.health?.hediffSet != null)
                {
                    foreach (Hediff h in contained.health.hediffSet.hediffs)
                    {
                        if (h == null || h.def == null) continue;
                        if (h.def.defName.StartsWith("PM_")) continue; // nos propres hediffs (dont le suivi de conversion) intacts
                        if (h is Hediff_Injury) continue; // déjà géré via le saignement + guérison finale
                        if (!h.def.isBad) continue;
                        if (h.Severity > 0f) h.Severity = 0f;
                    }
                }

                // La conversion peut prendre plusieurs jours : sans ça, le
                // pawn ressortirait affamé/épuisé faute d'avoir mangé/dormi
                // pendant tout ce temps (le conteneur ne suspend pas ses
                // besoins). On le maintient à niveau tout du long plutôt que
                // de ne réparer les dégâts qu'à la fin.
                if (parent.IsHashIntervalTick(500) && contained.needs?.AllNeeds != null)
                {
                    foreach (Need need in contained.needs.AllNeeds)
                    {
                        if (need == null) continue;
                        need.CurLevel = need.MaxLevel;
                    }
                }
            }
            catch (System.Exception e)
            {
                Log.Warning("[ProjectMoon Sweepers] Stabilisation du pawn en Capsule échouée : " + e.Message);
            }

            // Filet de sécurité résiduel : le patch Harmony devrait empêcher
            // toute mort, mais si ça arrivait quand même on n'éjecte pas un
            // cadavre bloquant indéfiniment la Capsule.
            if (Pod.ContainedPawn.Dead)
            {
                Messages.Message(
                    "PM_ConversionPod_DiedDuringConversion".Translate(Pod.ContainedPawn.LabelShort),
                    parent, MessageTypeDefOf.NegativeEvent, historical: true);
                CleanupPartialConversion(Pod.ContainedPawn);
                ResetProgress();
                Pod.EjectContents();
                return;
            }

            if (!IsLinked) return; // en pause tant que non reliée

            // Rien ne progresse tant que l'acier n'a pas été livré par un
            // pawn (voir WorkGiver_HaulSteelToConversionPod).
            if (!SteelPaid) return;

            // Un pawn déjà partiellement converti (éjecté plus tôt, revenu
            // dans une Capsule) reprend là où son hediff en est resté,
            // plutôt que de repartir de zéro et écraser sa progression.
            if (progress == 0f && fuelAccumulated == 0f)
            {
                HediffDef existingDef = DefDatabase<HediffDef>.GetNamedSilentFail(ConversionHediffDefName);
                Hediff existing = existingDef != null
                    ? Pod.ContainedPawn.health?.hediffSet?.GetFirstHediffOfDef(existingDef)
                    : null;
                if (existing != null && existing.Severity > 0f)
                {
                    progress = existing.Severity;
                    fuelAccumulated = progress * EffectiveFuelToConvert;
                    suitBoundGiven = true; // forcément déjà donné pour avoir une sévérité > 0
                    if (progress >= 0.33f) nightbornGiven = true;
                    if (progress >= 0.66f) liquidBodyGiven = true;
                }
            }

            // Dès que la conversion démarre réellement (acier livré + Mother
            // reliée), le gène "suit-body" est donné immédiatement — le
            // changement d'apparence commence tout de suite plutôt que
            // d'attendre la fin. Les autres gènes suivent progressivement
            // avec l'avancement, et un hediff de suivi rend la progression
            // visible/consultable en jeu.
            if (!suitBoundGiven)
            {
                GiveGeneIfMissing(Pod.ContainedPawn, "PM_SuitBound");
                suitBoundGiven = true;
            }
            EnsureConversionHediff(Pod.ContainedPawn);

            float drawn = pipeNet?.DrawLiquid(Props.fuelDrawPerTick) ?? 0f;
            fuelAccumulated += drawn;
            progress = Mathf.Clamp01(fuelAccumulated / EffectiveFuelToConvert);

            UpdateConversionHediffSeverity(Pod.ContainedPawn);

            if (!nightbornGiven && progress >= 0.33f)
            {
                GiveGeneIfMissing(Pod.ContainedPawn, "PM_Nightborn");
                nightbornGiven = true;
            }
            if (!liquidBodyGiven && progress >= 0.66f)
            {
                GiveGeneIfMissing(Pod.ContainedPawn, "PM_LiquidBody");
                liquidBodyGiven = true;
            }

            if (progress >= 1f)
            {
                CompleteConversion();
            }
        }

        private static void GiveGeneIfMissing(Pawn p, string geneDefName)
        {
            try
            {
                if (p?.genes == null) return;
                GeneDef geneDef = DefDatabase<GeneDef>.GetNamedSilentFail(geneDefName);
                if (geneDef == null) return;
                if (p.genes.HasActiveGene(geneDef)) return;
                p.genes.AddGene(geneDef, xenogene: true);
            }
            catch (System.Exception e)
            {
                Log.Warning($"[ProjectMoon Sweepers] Ajout progressif du gène {geneDefName} échoué : " + e.Message);
            }
        }

        private static void EnsureConversionHediff(Pawn p)
        {
            try
            {
                if (p?.health?.hediffSet == null) return;
                HediffDef hediffDef = DefDatabase<HediffDef>.GetNamedSilentFail(ConversionHediffDefName);
                if (hediffDef == null) return;
                if (p.health.hediffSet.GetFirstHediffOfDef(hediffDef) != null) return;

                Hediff h = HediffMaker.MakeHediff(hediffDef, p);
                p.health.AddHediff(h);
            }
            catch (System.Exception e)
            {
                Log.Warning("[ProjectMoon Sweepers] Ajout du hediff de conversion échoué : " + e.Message);
            }
        }

        private void UpdateConversionHediffSeverity(Pawn p)
        {
            try
            {
                if (p?.health?.hediffSet == null) return;
                HediffDef hediffDef = DefDatabase<HediffDef>.GetNamedSilentFail(ConversionHediffDefName);
                if (hediffDef == null) return;
                Hediff h = p.health.hediffSet.GetFirstHediffOfDef(hediffDef);
                if (h != null) h.Severity = progress;
            }
            catch (System.Exception e)
            {
                Log.Warning("[ProjectMoon Sweepers] Mise à jour du hediff de conversion échouée : " + e.Message);
            }
        }

        /// <summary>
        /// Retire les gènes progressifs et le hediff de suivi — utilisé
        /// uniquement dans le filet de sécurité résiduel en cas de mort
        /// (qui ne devrait normalement jamais arriver, voir
        /// Patch_PreventDeathInConversionPod). L'éjection normale, elle,
        /// NE nettoie PAS : la conversion continue passivement hors de la
        /// Capsule (voir EjectWithPenalty / HediffComp_ConversionProgress).
        /// </summary>
        private void CleanupPartialConversion(Pawn p)
        {
            try
            {
                if (p?.genes != null)
                {
                    foreach (string geneDefName in new[] { "PM_SuitBound", "PM_LiquidBody", "PM_Nightborn" })
                    {
                        GeneDef geneDef = DefDatabase<GeneDef>.GetNamedSilentFail(geneDefName);
                        Gene gene = geneDef != null ? p.genes.GetGene(geneDef) : null;
                        if (gene != null) p.genes.RemoveGene(gene);
                    }
                }
                if (p?.health?.hediffSet != null)
                {
                    HediffDef hediffDef = DefDatabase<HediffDef>.GetNamedSilentFail(ConversionHediffDefName);
                    Hediff h = hediffDef != null ? p.health.hediffSet.GetFirstHediffOfDef(hediffDef) : null;
                    if (h != null) p.health.RemoveHediff(h);
                }
            }
            catch (System.Exception e)
            {
                Log.Warning("[ProjectMoon Sweepers] Nettoyage de la conversion partielle échoué : " + e.Message);
            }

            suitBoundGiven = false;
            liquidBodyGiven = false;
            nightbornGiven = false;
        }

        private void ResetProgress()
        {
            progress = 0f;
            fuelAccumulated = 0f;
            steelDelivered = 0;
            suitBoundGiven = false;
            liquidBodyGiven = false;
            nightbornGiven = false;
        }

        public void CancelConversion() => ResetProgress();

        /// <summary>
        /// Éjecte le pawn contenu SANS toucher aux gènes/au hediff déjà
        /// donnés — la conversion continue d'elle-même, passivement, hors
        /// de la Capsule (bien plus lentement, avec des malus de
        /// Manipulation/Déplacement/Conscience d'autant plus forts que la
        /// progression était faible — voir HediffComp_ConversionProgress).
        /// </summary>
        public void EjectWithPenalty()
        {
            ResetProgress();
            Pod?.EjectContents();
        }

        private void CompleteConversion()
        {
            Pawn convert = Pod.ContainedPawn;
            if (convert == null) return;

            // Retire le pawn du conteneur avant de le respawn.
            Pod.GetDirectlyHeldThings().Remove(convert);

            IntVec3 spawnCell = (parent as Building)?.InteractionCell ?? parent.Position;
            GenSpawn.Spawn(convert, spawnCell, parent.Map);

            // Xénotype, idéologie, faction, guérison, retrait du hediff de
            // suivi — logique partagée avec la conversion passive hors
            // Capsule (voir HediffComp_ConversionProgress).
            ConversionUtils.FinalizeConversion(convert);

            ResetProgress();
        }

        public override string CompInspectStringExtra()
        {
            string netInfo = pipeNet != null
                ? "PM_Network_FuelStored".Translate(Mathf.FloorToInt(pipeNet.TotalStored))
                : "PM_Network_NotConnected".Translate();
            string linkInfo = IsLinked ? "PM_Network_LinkedToMother".Translate() : "PM_ConversionPod_NotLinkedStatus".Translate();

            // Indicateur du module de vitesse — seul type autorisé sur la Capsule.
            int g = GestationModules;
            int speedPct = Mathf.RoundToInt(100f * (Props.fuelToConvert / EffectiveFuelToConvert));
            string speedIndicator = $"\n{"PM_Chamber_SpeedIndicator".Translate(speedPct, g)}";

            if (!IsConverting)
            {
                return $"{linkInfo}{speedIndicator}\n{netInfo}";
            }

            string steelInfo = SteelPaid ? null : $"\n{"PM_ConversionPod_SteelStatus".Translate(steelDelivered, Props.steelCost)}";
            return $"{linkInfo}{steelInfo}{speedIndicator}\n{netInfo}";
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref progress, "PM_convProgress", 0f);
            Scribe_Values.Look(ref fuelAccumulated, "PM_convFuelAcc", 0f);
            Scribe_Values.Look(ref steelDelivered, "PM_convSteelDelivered", 0);
        }
    }
}
