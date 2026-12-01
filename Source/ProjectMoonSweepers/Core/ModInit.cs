using System;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace ProjectMoonSweepers
{
    /// <summary>
    /// Point d'entrée du mod. Initialise Harmony et enregistre tous les patches.
    /// RimWorld appelle StaticConstructorOnStartup au démarrage du jeu.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class ProjectMoonSweepersMod
    {
        public const string HarmonyId = "Althar.ProjectMoonSweepers";

        static ProjectMoonSweepersMod()
        {
            var harmony = new Harmony(HarmonyId);

            // Patches déclarés via attributs [HarmonyPatch]
            harmony.PatchAll();

            // Patch manuel : pensées de faim → inactives pour les Sweepers.
            // On cherche la classe par nom de string pour éviter un crash
            // si elle a été renommée entre versions de RimWorld.
            PatchFoodThoughts(harmony);

            // Patch manuel : force la culture Sweeper sur l'idéo qui a le meme.
            // Vérifie l'existence de RecachePrecepts avant de patcher.
            TryPatchCulture(harmony);

            // Patch manuel : barrière linguistique sur le commerce (TradeSession).
            TryPatchLanguage(harmony);

            // Patch manuel : les Sweepers peuvent toujours nettoyer.
            TryPatchCleaning(harmony);

            // Patch manuel : démarre le job de sacrifice APRÈS le StopAll()
            // interne de MentalStateHandler.TryStartMentalState.
            TryPatchMotherSacrifice(harmony);

            // Patch manuel : supprime l'alerte "besoin d'une source de repas"
            // pour une colonie 100% Sweeper.
            TryPatchMealAlert(harmony);

            // Patch manuel : nettoie les relations familiales/amoureuses de
            // tout Sweeper généré, dès la génération elle-même — attrape
            // aussi l'écran de personnalisation des colons de départ, avant
            // même que la carte existe.
            TryPatchSweeperGenRelations(harmony);

            // Patch manuel : GeneratePawnRelations est un second point
            // d'entrée SÉPARÉ de GeneratePawn, spécifiquement pour tisser
            // les relations entre plusieurs colons de départ — confirmé via
            // une trace de crash d'un autre mod montrant cet appel précis.
            TryPatchGeneratePawnRelations(harmony);

            // Patch manuel : nettoie aussi les relations au moment exact où
            // un pawn DEVIENT Sweeper (assignation du xénotype), qui peut
            // arriver après sa génération — l'écran de personnalisation des
            // colons de départ génère d'abord un pawn brut, puis assigne le
            // xénotype séparément, après nos deux patches précédents.
            TryPatchSetXenotype(harmony);

            // Patch manuel : garde-fou final — annule toute relation
            // non-autorisée (tout sauf Voisin/Famille choisie) touchant un
            // Sweeper, dès qu'elle est ajoutée, peu importe le chemin
            // d'appel ou le timing (ferme l'écart des correctifs précédents,
            // notamment pour les relations parent/enfant).
            TryPatchLogAddDirectRelation(harmony);

            // Patch manuel : bloque récolte d'organe / pose d'implant sur
            // organe interne pour un pawn au corps liquide (PM_LiquidBody).
            TryPatchLiquidBodySurgery(harmony);

            // Patch manuel : empêche toute blessure/maladie de cibler un
            // organe interne pour un pawn au corps liquide.
            TryPatchLiquidBodyNoInternalHarm(harmony);

            // Patch manuel : supprime la pensée "partage un lit" pour un
            // Sweeper dont le lit assigné est une Fosse/un Nid Sweeper.
            TryPatchSuppressBedSharingThought(harmony);

            Log.Message("[ProjectMoon Sweepers] Mod initialisé. Patches Harmony appliqués.");

            // Diagnostic : liste tous les XenotypeDef enregistrés au démarrage,
            // pour vérifier si PM_Sweeper est bien reconnu par le jeu (et donc
            // que le souci de non-affichage dans le sélecteur de personnage est
            // un filtre d'UI, pas un échec d'enregistrement du Def lui-même).
            LogRegisteredXenotypes();
        }

        private static void LogRegisteredXenotypes()
        {
            var all = DefDatabase<XenotypeDef>.AllDefsListForReading;
            Log.Message($"[ProjectMoon Sweepers] Xénotype : {all.Count} XenotypeDef enregistré(s) au total :");
            foreach (XenotypeDef x in all)
            {
                Log.Message($"[ProjectMoon Sweepers] Xénotype :   -> {x.defName} (label={x.label}, inheritable={x.inheritable})");
            }
        }

        /// <summary>
        /// Patche le getter de Pawn.CombinedDisabledWorkTags (postfix) pour
        /// retirer Cleaning des tags désactivés des Sweepers. Vérifie l'existence
        /// de la propriété avant de patcher.
        /// </summary>
        private static void TryPatchCleaning(Harmony harmony)
        {
            MethodInfo original = AccessTools.PropertyGetter(typeof(Pawn), "CombinedDisabledWorkTags");
            if (original == null)
            {
                Log.Warning("[ProjectMoon Sweepers] Pawn.CombinedDisabledWorkTags introuvable — garantie de nettoyage ignorée.");
                return;
            }

            MethodInfo postfix = typeof(Patch_Pawn_CombinedDisabledWorkTags)
                .GetMethod(nameof(Patch_Pawn_CombinedDisabledWorkTags.Postfix));

            try
            {
                harmony.Patch(original, postfix: new HarmonyMethod(postfix));
                Log.Message("[ProjectMoon Sweepers] Patch garantie de nettoyage appliqué.");
            }
            catch (System.Exception e)
            {
                Log.Warning("[ProjectMoon Sweepers] Échec du patch garantie de nettoyage (ignoré) : " + e.Message);
            }
        }

        /// <summary>
        /// Patche MentalStateHandler.TryStartMentalState (postfix) pour
        /// démarrer le job de sacrifice une fois le StopAll() interne du
        /// handler terminé. Journalise explicitement toutes les surcharges
        /// trouvées par réflexion avant de patcher, pour diagnostiquer un
        /// éventuel échec silencieux (surcharge multiple, signature
        /// différente de celle observée dans la trace de jeu).
        /// </summary>
        private static void TryPatchMotherSacrifice(Harmony harmony)
        {
            MethodInfo[] candidates = typeof(MentalStateHandler)
                .GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .Where(m => m.Name == "TryStartMentalState")
                .ToArray();

            Log.Message($"[ProjectMoon Sweepers] Sacrifice : {candidates.Length} surcharge(s) de MentalStateHandler.TryStartMentalState trouvée(s).");
            foreach (MethodInfo m in candidates)
            {
                string paramList = string.Join(", ", m.GetParameters().Select(p => $"{p.ParameterType.Name} {p.Name}"));
                Log.Message($"[ProjectMoon Sweepers] Sacrifice :   -> ({paramList})");
            }

            if (candidates.Length == 0)
            {
                Log.Warning("[ProjectMoon Sweepers] Sacrifice : MentalStateHandler.TryStartMentalState introuvable — le sacrifice ne fonctionnera pas.");
                return;
            }

            // Cible la surcharge à 9 paramètres observée dans la trace de jeu
            // (MentalStateDef, string, bool, bool, bool, Pawn, bool, bool, bool).
            // À défaut, si une seule surcharge existe, on la prend telle quelle.
            MethodInfo original = candidates.FirstOrDefault(m => m.GetParameters().Length == 9)
                ?? (candidates.Length == 1 ? candidates[0] : null);

            if (original == null)
            {
                Log.Warning("[ProjectMoon Sweepers] Sacrifice : impossible de déterminer la bonne surcharge (plusieurs candidates, aucune à 9 paramètres) — patch non appliqué.");
                return;
            }

            MethodInfo postfix = typeof(Patch_MotherSacrifice_JobStart)
                .GetMethod(nameof(Patch_MotherSacrifice_JobStart.Postfix));

            try
            {
                harmony.Patch(original, postfix: new HarmonyMethod(postfix));
                Log.Message("[ProjectMoon Sweepers] Sacrifice : patch appliqué avec succès sur TryStartMentalState.");
            }
            catch (System.Exception e)
            {
                Log.Error("[ProjectMoon Sweepers] Sacrifice : échec de l'application du patch : " + e);
            }
        }

        /// <summary>
        /// Patche PawnGenerator.GeneratePawn (postfix) pour nettoyer les
        /// relations de tout Sweeper généré, quel que soit le point de
        /// génération (Chambre, écran de personnalisation des colons de
        /// départ, etc.). GeneratePawn peut avoir plusieurs surcharges —
        /// on cible celle qui prend un PawnGenerationRequest et retourne un
        /// Pawn (la plus courante), et on journalise ce qu'on trouve avant
        /// de patcher, comme pour TryPatchMotherSacrifice.
        /// </summary>
        private static void TryPatchSweeperGenRelations(Harmony harmony)
        {
            var candidates = new System.Collections.Generic.List<MethodInfo>();
            foreach (MethodInfo m in typeof(PawnGenerator).GetMethods(
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (m.Name == "GeneratePawn" && m.ReturnType == typeof(Pawn))
                    candidates.Add(m);
            }

            Log.Message($"[ProjectMoon Sweepers] Génération Sweeper : {candidates.Count} surcharge(s) de PawnGenerator.GeneratePawn retournant Pawn trouvée(s).");

            MethodInfo postfix = typeof(Patch_StripSweeperGenRelations)
                .GetMethod(nameof(Patch_StripSweeperGenRelations.Postfix));

            foreach (MethodInfo original in candidates)
            {
                string paramList = string.Join(", ", System.Array.ConvertAll(
                    original.GetParameters(), p => p.ParameterType.Name));
                Log.Message($"[ProjectMoon Sweepers] Génération Sweeper :   -> ({paramList})");

                try
                {
                    harmony.Patch(original, postfix: new HarmonyMethod(postfix));
                    Log.Message($"[ProjectMoon Sweepers] Génération Sweeper : patch appliqué sur GeneratePawn({paramList}).");
                }
                catch (System.Exception e)
                {
                    Log.Error($"[ProjectMoon Sweepers] Génération Sweeper : échec du patch sur GeneratePawn({paramList}) : {e}");
                }
            }
        }

        /// <summary>
        /// Patche Verse.PawnGenerator.GeneratePawnRelations (postfix) — le
        /// point d'entrée SÉPARÉ (confirmé via une trace de crash d'un
        /// autre mod : PawnRelationWorker_Lover.CreateRelation →
        /// AddDirectRelation, appelée depuis GeneratePawnRelations) qui
        /// tisse les relations entre plusieurs colons de départ, après que
        /// chaque pawn individuel a déjà été généré. Recherche par nom
        /// plutôt que par signature exacte (peut avoir "ref" ou pas selon
        /// la version), journalise ce qui est trouvé avant de patcher.
        /// </summary>
        private static void TryPatchGeneratePawnRelations(Harmony harmony)
        {
            var candidates = new System.Collections.Generic.List<MethodInfo>();
            foreach (MethodInfo m in typeof(PawnGenerator).GetMethods(
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (m.Name == "GeneratePawnRelations")
                    candidates.Add(m);
            }

            Log.Message($"[ProjectMoon Sweepers] Relations Sweeper : {candidates.Count} surcharge(s) de PawnGenerator.GeneratePawnRelations trouvée(s).");

            MethodInfo prefix = typeof(Patch_StripSweeperGenRelations)
                .GetMethod(nameof(Patch_StripSweeperGenRelations.PrefixRelationsStep));
            MethodInfo postfix = typeof(Patch_StripSweeperGenRelations)
                .GetMethod(nameof(Patch_StripSweeperGenRelations.PostfixRelationsStep));
            MethodInfo finalizer = typeof(Patch_GeneratePawnRelations_Guard)
                .GetMethod(nameof(Patch_GeneratePawnRelations_Guard.Finalizer));

            foreach (MethodInfo original in candidates)
            {
                string paramList = string.Join(", ", System.Array.ConvertAll(
                    original.GetParameters(), p => (p.ParameterType.IsByRef ? "ref " : "") + p.ParameterType.Name));
                Log.Message($"[ProjectMoon Sweepers] Relations Sweeper :   -> ({paramList})");

                try
                {
                    harmony.Patch(original,
                        prefix: new HarmonyMethod(prefix),
                        postfix: new HarmonyMethod(postfix),
                        finalizer: new HarmonyMethod(finalizer));
                    Log.Message($"[ProjectMoon Sweepers] Relations Sweeper : patch appliqué (avec finalizer anti-crash) sur GeneratePawnRelations({paramList}).");
                }
                catch (System.Exception e)
                {
                    Log.Error($"[ProjectMoon Sweepers] Relations Sweeper : échec du patch sur GeneratePawnRelations({paramList}) : {e}");
                }
            }
        }

        /// <summary>
        /// Patche Pawn_GeneTracker.SetXenotype (postfix) — le moment exact
        /// où un pawn devient Sweeper. Recherche par préfixe de nom
        /// ("SetXenotype") pour couvrir d'éventuelles surcharges/variantes,
        /// journalise ce qui est trouvé avant de patcher.
        /// </summary>
        private static void TryPatchSetXenotype(Harmony harmony)
        {
            var candidates = new System.Collections.Generic.List<MethodInfo>();
            foreach (MethodInfo m in typeof(Pawn_GeneTracker).GetMethods(
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (m.Name.StartsWith("SetXenotype"))
                    candidates.Add(m);
            }

            Log.Message($"[ProjectMoon Sweepers] Xénotype assigné : {candidates.Count} méthode(s) Pawn_GeneTracker.SetXenotype* trouvée(s).");

            MethodInfo postfix = typeof(Patch_StripSweeperGenRelations)
                .GetMethod(nameof(Patch_StripSweeperGenRelations.PostfixSetXenotype));

            foreach (MethodInfo original in candidates)
            {
                string paramList = string.Join(", ", System.Array.ConvertAll(
                    original.GetParameters(), p => p.ParameterType.Name));
                Log.Message($"[ProjectMoon Sweepers] Xénotype assigné :   -> {original.Name}({paramList})");

                try
                {
                    harmony.Patch(original, postfix: new HarmonyMethod(postfix));
                    Log.Message($"[ProjectMoon Sweepers] Xénotype assigné : patch appliqué sur {original.Name}({paramList}).");
                }
                catch (System.Exception e)
                {
                    Log.Error($"[ProjectMoon Sweepers] Xénotype assigné : échec du patch sur {original.Name}({paramList}) : {e}");
                }
            }
        }

        /// <summary>
        /// Patche Pawn_RelationsTracker.AddDirectRelation en garde-fou final —
        /// voir Patch_LogAddDirectRelation pour le détail.
        /// </summary>
        /// <summary>
        /// Patche Pawn_HealthTracker.AddHediff (prefix) pour empêcher toute
        /// blessure/maladie de cibler un organe interne chez un pawn au
        /// corps liquide. Deux surcharges possibles (Hediff existant vs
        /// HediffDef à construire) — chacune reçoit son propre prefix
        /// dédié dans Patch_LiquidBodyNoInternalHarm, choisi selon les
        /// paramètres trouvés par réflexion.
        /// </summary>
        private static void TryPatchLiquidBodyNoInternalHarm(Harmony harmony)
        {
            var candidates = new System.Collections.Generic.List<MethodInfo>();
            foreach (MethodInfo m in typeof(Pawn_HealthTracker).GetMethods(
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (m.Name == "AddHediff")
                    candidates.Add(m);
            }

            Log.Message($"[ProjectMoon Sweepers] Organes internes : {candidates.Count} surcharge(s) de Pawn_HealthTracker.AddHediff trouvée(s).");

            MethodInfo prefixHediff = typeof(Patch_LiquidBodyNoInternalHarm)
                .GetMethod(nameof(Patch_LiquidBodyNoInternalHarm.PrefixHediffInstance));
            MethodInfo prefixDef = typeof(Patch_LiquidBodyNoInternalHarm)
                .GetMethod(nameof(Patch_LiquidBodyNoInternalHarm.PrefixHediffDef));

            foreach (MethodInfo original in candidates)
            {
                System.Reflection.ParameterInfo[] parameters = original.GetParameters();
                string paramList = string.Join(", ", System.Array.ConvertAll(parameters, p => p.ParameterType.Name));
                Log.Message($"[ProjectMoon Sweepers] Organes internes :   -> ({paramList})");

                bool takesHediffInstance = parameters.Length > 0 && parameters[0].ParameterType == typeof(Hediff);
                bool takesHediffDef = parameters.Length > 0 && parameters[0].ParameterType == typeof(HediffDef);

                if (!takesHediffInstance && !takesHediffDef)
                {
                    Log.Warning($"[ProjectMoon Sweepers] Organes internes : surcharge AddHediff({paramList}) non reconnue — ignorée.");
                    continue;
                }

                MethodInfo chosenPrefix = takesHediffInstance ? prefixHediff : prefixDef;

                try
                {
                    harmony.Patch(original, prefix: new HarmonyMethod(chosenPrefix));
                    Log.Message($"[ProjectMoon Sweepers] Organes internes : patch appliqué sur AddHediff({paramList}).");
                }
                catch (System.Exception e)
                {
                    Log.Error($"[ProjectMoon Sweepers] Organes internes : échec du patch sur AddHediff({paramList}) : {e}");
                }
            }
        }

        /// <summary>
        /// Patche RecipeDef.AvailableOnNow (postfix) pour bloquer récolte
        /// d'organe / pose d'implant interne sur un pawn au corps liquide.
        /// Peut avoir plusieurs surcharges (avec/sans BodyPartRecord) —
        /// recherche par nom, journalise ce qui est trouvé avant de patcher.
        /// </summary>
        private static void TryPatchLiquidBodySurgery(Harmony harmony)
        {
            var candidates = new System.Collections.Generic.List<MethodInfo>();
            foreach (MethodInfo m in typeof(RecipeDef).GetMethods(
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (m.Name == "AvailableOnNow" && m.ReturnType == typeof(bool))
                    candidates.Add(m);
            }

            Log.Message($"[ProjectMoon Sweepers] Chirurgie corps liquide : {candidates.Count} surcharge(s) de RecipeDef.AvailableOnNow trouvée(s).");

            MethodInfo postfix = typeof(Patch_LiquidBodySurgeryBlock)
                .GetMethod(nameof(Patch_LiquidBodySurgeryBlock.Postfix));

            foreach (MethodInfo original in candidates)
            {
                string paramList = string.Join(", ", System.Array.ConvertAll(
                    original.GetParameters(), p => p.ParameterType.Name));
                Log.Message($"[ProjectMoon Sweepers] Chirurgie corps liquide :   -> ({paramList})");

                try
                {
                    harmony.Patch(original, postfix: new HarmonyMethod(postfix));
                    Log.Message($"[ProjectMoon Sweepers] Chirurgie corps liquide : patch appliqué sur AvailableOnNow({paramList}).");
                }
                catch (System.Exception e)
                {
                    Log.Error($"[ProjectMoon Sweepers] Chirurgie corps liquide : échec du patch sur AvailableOnNow({paramList}) : {e}");
                }
            }
        }

        /// <summary>
        /// Patche RimWorld.ThoughtWorker.CurrentState(Pawn) — répartiteur
        /// commun à toutes les sous-classes de ThoughtWorker (confirmé réel
        /// via une trace de pile observée plus tôt) — pour supprimer la
        /// pensée "partage un lit" chez un Sweeper occupant une Fosse/un
        /// Nid Sweeper.
        /// </summary>
        private static void TryPatchSuppressBedSharingThought(Harmony harmony)
        {
            try
            {
                var candidates = new System.Collections.Generic.List<MethodInfo>();
                foreach (MethodInfo m in typeof(ThoughtWorker).GetMethods(
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    if (m.Name == "CurrentState" && m.GetParameters().Length == 1)
                        candidates.Add(m);
                }

                Log.Message($"[ProjectMoon Sweepers] Partage de lit : {candidates.Count} surcharge(s) de ThoughtWorker.CurrentState(Pawn) trouvée(s).");

                if (candidates.Count == 0)
                {
                    Log.Warning("[ProjectMoon Sweepers] Partage de lit : aucune surcharge trouvée — patch ignoré.");
                    return;
                }

                MethodInfo postfix = typeof(Patch_SuppressBedSharingThought)
                    .GetMethod(nameof(Patch_SuppressBedSharingThought.Postfix));

                foreach (MethodInfo original in candidates)
                {
                    harmony.Patch(original, postfix: new HarmonyMethod(postfix));
                    Log.Message($"[ProjectMoon Sweepers] Partage de lit : patch appliqué sur {original.DeclaringType?.Name}.CurrentState.");
                }

                // Variante sociale — au cas où le malus soit en fait
                // dispatché via CurrentSocialState(Pawn,Pawn) plutôt que
                // CurrentState(Pawn).
                var socialCandidates = new System.Collections.Generic.List<MethodInfo>();
                foreach (MethodInfo m in typeof(ThoughtWorker).GetMethods(
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    if (m.Name == "CurrentSocialState" && m.GetParameters().Length == 2)
                        socialCandidates.Add(m);
                }

                Log.Message($"[ProjectMoon Sweepers] Partage de lit : {socialCandidates.Count} surcharge(s) de ThoughtWorker.CurrentSocialState(Pawn,Pawn) trouvée(s).");

                MethodInfo postfixSocial = typeof(Patch_SuppressBedSharingThought)
                    .GetMethod(nameof(Patch_SuppressBedSharingThought.PostfixSocial));

                foreach (MethodInfo original in socialCandidates)
                {
                    harmony.Patch(original, postfix: new HarmonyMethod(postfixSocial));
                    Log.Message($"[ProjectMoon Sweepers] Partage de lit : patch appliqué sur {original.DeclaringType?.Name}.CurrentSocialState.");
                }
            }
            catch (System.Exception e)
            {
                Log.Error("[ProjectMoon Sweepers] Partage de lit : échec du patch : " + e);
            }
        }

        private static void TryPatchLogAddDirectRelation(Harmony harmony)
        {
            var candidates = new System.Collections.Generic.List<MethodInfo>();
            foreach (MethodInfo m in typeof(Pawn_RelationsTracker).GetMethods(
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (m.Name == "AddDirectRelation")
                    candidates.Add(m);
            }

            Log.Message($"[ProjectMoon Sweepers] Garde-fou relations : {candidates.Count} surcharge(s) de AddDirectRelation trouvée(s).");

            MethodInfo postfix = typeof(Patch_LogAddDirectRelation)
                .GetMethod(nameof(Patch_LogAddDirectRelation.Postfix));

            foreach (MethodInfo original in candidates)
            {
                string paramList = string.Join(", ", System.Array.ConvertAll(
                    original.GetParameters(), p => p.ParameterType.Name));
                Log.Message($"[ProjectMoon Sweepers] Garde-fou relations :   -> ({paramList})");

                try
                {
                    harmony.Patch(original, postfix: new HarmonyMethod(postfix));
                    Log.Message($"[ProjectMoon Sweepers] Garde-fou relations : patch appliqué sur AddDirectRelation({paramList}).");
                }
                catch (System.Exception e)
                {
                    Log.Error($"[ProjectMoon Sweepers] Garde-fou relations : échec du patch sur AddDirectRelation({paramList}) : {e}");
                }
            }
        }

        /// <summary>
        /// Cherche par réflexion toute classe Alert dont le nom contient
        /// "Meal" ou "Food" (plutôt que de deviner le defName exact — on a
        /// déjà eu une mauvaise surprise à deviner un nom de champ sur
        /// PawnRelationDef) et patche sa méthode GetReport() pour supprimer
        /// l'alerte quand la colonie est 100% Sweeper — couvre à la fois
        /// "besoin d'une source de repas" et "à court de nourriture".
        /// Journalise explicitement les classes trouvées avant de patcher.
        /// </summary>
        private static void TryPatchMealAlert(Harmony harmony)
        {
            System.Type alertBaseType = typeof(Alert);
            var candidates = new System.Collections.Generic.List<System.Type>();
            foreach (System.Type t in alertBaseType.Assembly.GetTypes())
            {
                if (!alertBaseType.IsAssignableFrom(t)) continue;
                bool nameMatches =
                    t.Name.IndexOf("Meal", System.StringComparison.OrdinalIgnoreCase) >= 0
                    || t.Name.IndexOf("Food", System.StringComparison.OrdinalIgnoreCase) >= 0;
                if (nameMatches)
                {
                    candidates.Add(t);
                }
            }

            Log.Message($"[ProjectMoon Sweepers] Alertes repas/nourriture : {candidates.Count} classe(s) Alert contenant 'Meal' ou 'Food' trouvée(s).");

            foreach (System.Type alertType in candidates)
            {
                Log.Message($"[ProjectMoon Sweepers] Alertes repas/nourriture :   -> {alertType.FullName}");

                MethodInfo getReport = alertType.GetMethod("GetReport",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (getReport == null)
                {
                    Log.Warning($"[ProjectMoon Sweepers] Alertes repas/nourriture : pas de méthode GetReport() trouvée sur {alertType.FullName} — patch ignoré pour cette classe.");
                    continue;
                }

                try
                {
                    harmony.Patch(getReport, postfix: new HarmonyMethod(
                        typeof(Patch_SuppressMealAlert).GetMethod(nameof(Patch_SuppressMealAlert.Postfix))));
                    Log.Message($"[ProjectMoon Sweepers] Alertes repas/nourriture : patch appliqué sur {alertType.FullName}.GetReport().");
                }
                catch (System.Exception e)
                {
                    Log.Error($"[ProjectMoon Sweepers] Alertes repas/nourriture : échec du patch sur {alertType.FullName} : {e}");
                }
            }
        }

        /// <summary>
        /// Patche Dialog_Trade.PostOpen (postfix) pour fermer la fenêtre de
        /// commerce et afficher un message chiffré si le colon et le marchand
        /// ne partagent pas la même langue (sauf si Traduction recherchée).
        /// </summary>
        private static void TryPatchLanguage(Harmony harmony)
        {
            MethodInfo original = AccessTools.Method(typeof(Dialog_Trade), "PostOpen");
            if (original == null)
            {
                Log.Warning("[ProjectMoon Sweepers] Dialog_Trade.PostOpen introuvable — barrière linguistique du commerce ignorée.");
                return;
            }

            MethodInfo postfix = typeof(Patch_Dialog_Trade_PostOpen)
                .GetMethod(nameof(Patch_Dialog_Trade_PostOpen.Postfix));

            try
            {
                harmony.Patch(original, postfix: new HarmonyMethod(postfix));
                Log.Message("[ProjectMoon Sweepers] Patch barrière linguistique appliqué.");
            }
            catch (System.Exception e)
            {
                Log.Warning("[ProjectMoon Sweepers] Échec du patch barrière linguistique (ignoré) : " + e.Message);
            }
        }

        /// <summary>
        /// Patche Ideo.RecachePrecepts (postfix) pour forcer la culture Sweeper
        /// sur les idéologies possédant le meme Sweeper. Le postfix ne fait que
        /// réassigner ideo.culture (aucune récursion). Vérifie l'existence de la
        /// méthode avant de patcher pour ne pas casser les autres patches.
        /// </summary>
        private static void TryPatchCulture(Harmony harmony)
        {
            MethodInfo original = typeof(Ideo).GetMethod(
                "RecachePrecepts",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public
            );

            if (original == null)
            {
                Log.Warning("[ProjectMoon Sweepers] Ideo.RecachePrecepts introuvable — culture Sweeper non forcée.");
                return;
            }

            MethodInfo postfix = typeof(Patch_Ideo_RecachePrecepts)
                .GetMethod(nameof(Patch_Ideo_RecachePrecepts.Postfix));

            harmony.Patch(original, postfix: new HarmonyMethod(postfix));
            Log.Message("[ProjectMoon Sweepers] Patch culture Sweeper appliqué.");
        }

        /// <summary>
        /// Cherche ThoughtWorker_FoodWanting (ou son équivalent selon la version)
        /// et patche CurrentStateInternal pour retourner Inactive sur les Sweepers.
        /// Ne fait rien si la classe n'existe pas dans cette version du jeu.
        /// </summary>
        private static void PatchFoodThoughts(Harmony harmony)
        {
            // Noms possibles selon la version de RimWorld
            string[] candidateTypeNames = new[]
            {
                "RimWorld.ThoughtWorker_FoodWanting",
                "RimWorld.ThoughtWorker_Hungry",      // Nom alternatif possible en 1.6
            };

            Type? thoughtWorkerType = null;
            foreach (string typeName in candidateTypeNames)
            {
                thoughtWorkerType = GenTypes.GetTypeInAnyAssembly(typeName, null);
                if (thoughtWorkerType != null) break;
            }

            if (thoughtWorkerType == null)
            {
                // Classe absente dans cette version — le suppressedNeeds du gène
                // se charge de bloquer la faim, ce patch est optionnel.
                Log.Message("[ProjectMoon Sweepers] ThoughtWorker faim introuvable — patch optionnel ignoré.");
                return;
            }

            MethodInfo? original = thoughtWorkerType.GetMethod(
                "CurrentStateInternal",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public
            );

            if (original == null)
            {
                Log.Warning("[ProjectMoon Sweepers] CurrentStateInternal introuvable sur ThoughtWorker faim.");
                return;
            }

            MethodInfo postfix = typeof(Patch_FoodThoughtWorker_Manual)
                .GetMethod(nameof(Patch_FoodThoughtWorker_Manual.Postfix))!;

            harmony.Patch(original, postfix: new HarmonyMethod(postfix));
            Log.Message($"[ProjectMoon Sweepers] Patch pensées faim appliqué sur {thoughtWorkerType.Name}.");
        }
    }

    /// <summary>
    /// Postfix pour ThoughtWorker_FoodWanting.CurrentStateInternal.
    /// Appliqué manuellement depuis ModInit pour éviter la dépendance au typeof.
    /// </summary>
    public static class Patch_FoodThoughtWorker_Manual
    {
        public static void Postfix(Pawn p, ref ThoughtState __result)
        {
            if (SweeperUtils.IsSweeper(p))
                __result = ThoughtState.Inactive;
        }
    }
}
