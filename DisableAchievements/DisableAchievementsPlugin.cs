using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using Constance;
using Btf.Achievements;

namespace DisableAchievements
{
    [BepInPlugin("com.ilgax.disableachievements", "Disable Steam Achievements", "1.0.0")]
    public class DisableAchievementsPlugin : BaseUnityPlugin
    {
        private static ConfigEntry<bool> _enableSteamAchievements;

        private void Awake()
        {
            _enableSteamAchievements = Config.Bind("General", "EnableSteamAchievements", false, "If true, achievements are sent to Steam/Platform. If false, they are only unlocked internally.");
            
            Harmony.CreateAndPatchAll(typeof(DisableAchievementsPlugin));
            Logger.LogInfo("Disable Achievements Mod Loaded");
        }

        [HarmonyPatch(typeof(CConAchievementManager), nameof(CConAchievementManager.UnlockAchievement))]
        [HarmonyPrefix]
        public static bool UnlockAchievement_Prefix(CConAchievementManager __instance, ConAchievementId toUnlock)
        {
            if (_enableSteamAchievements.Value)
            {
                return true; // Run original method
            }

            // Logic to unlock internally but skip platform
            UnlockInternally(__instance, toUnlock);

            return false; // Skip original method
        }

        private static void UnlockInternally(CConAchievementManager instance, ConAchievementId toUnlock)
        {
            // 1. Check if already unlocked
            // method: private static bool HasUnlocked(ConAchievementId id)
            var hasUnlockedMethod = AccessTools.Method(typeof(CConAchievementManager), "HasUnlocked", new Type[] { typeof(ConAchievementId) });
            bool isUnlocked = (bool)hasUnlockedMethod.Invoke(null, new object[] { toUnlock });

            if (!isUnlocked)
            {
                // 2. Unlock internally: ConMonoBehaviour.SceneRegistry.Save.SetBool(toUnlock.GetPersistenceId(), true);
                
                // Reflection to get ConMonoBehaviour.SceneRegistry (protected static property)
                var sceneRegistryProp = AccessTools.Property(typeof(ConMonoBehaviour), "SceneRegistry");
                var sceneRegistry = sceneRegistryProp.GetValue(null);

                // Reflection to get .Save property from registry
                var saveProp = AccessTools.Property(sceneRegistry.GetType(), "Save");
                var saveObj = saveProp.GetValue(sceneRegistry);

                // Reflection to call .SetBool(ConPersistenceId, bool) on save object
                var setBoolMethod = AccessTools.Method(saveObj.GetType(), "SetBool", new Type[] { typeof(ConPersistenceId), typeof(bool) });
                setBoolMethod.Invoke(saveObj, new object[] { toUnlock.GetPersistenceId(), true });

                // Log
                Debug.Log($"[DisableAchievements] Unlocked achievement internally: {toUnlock}");

                // 3. Check for "All Achievements" meta-achievement
                if (toUnlock != ConAchievements.AllAchievements)
                {
                    var checkMethod = AccessTools.Method(typeof(CConAchievementManager), "CheckAllAchievementsAchievement");
                    checkMethod.Invoke(instance, null);
                }
            }
        }
    }
}
