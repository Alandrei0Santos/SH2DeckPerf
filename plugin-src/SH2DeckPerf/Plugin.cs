using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using AtLib.AtGraphics.AtImageEffect;

namespace SH2DeckPerf
{
    [BepInPlugin("com.deck.sh2perf", "SH2DeckPerf", "1.0.0")]
    public class Plugin : BasePlugin
    {
        internal static new ManualLogSource Log;
        internal const int SteamDeckQualityValue = 6;
        internal const Game.UI.Camp.CampPcConfigListView.ePcConfigType DumpyRingoConfigType =
            (Game.UI.Camp.CampPcConfigListView.ePcConfigType)100;
        internal const bool DumpyRingoDefaultBool = true;
        internal const int DumpyRingoDefaultInt = 1; // 0 = OFF, 1 = ON

        // Preset state
        public static ConfigEntry<bool> SteamDeckPresetActive;

        // Gameplay Mods
        public static ConfigEntry<bool> DumpyRingoEnabled;

        internal static readonly Dictionary<string, string> DumpyBundleMap =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // GPU Post-Processing toggles
        public static ConfigEntry<bool> DisableSSAO;
        public static ConfigEntry<bool> DisableMotionBlur;
        public static ConfigEntry<bool> DisableDepthOfField;
        public static ConfigEntry<bool> DisableBloom;
        public static ConfigEntry<bool> DisableGlow;
        public static ConfigEntry<bool> DisableFXAA;
        public static ConfigEntry<bool> DisableChromaticAberration;

        // Bloom & Glow optimization
        public static ConfigEntry<bool> OptimizeBloomGlow;

        // URP Pipeline
        public static ConfigEntry<bool> OverrideShadowCascades;
        public static ConfigEntry<int> ShadowCascadeCount;
        public static ConfigEntry<bool> OverrideShadowDistance;
        public static ConfigEntry<float> ShadowDistance;
        public static ConfigEntry<bool> OverrideMainLightShadowRes;
        public static ConfigEntry<int> MainLightShadowResolution;
        public static ConfigEntry<bool> DisableAdditionalLightShadows;
        public static ConfigEntry<bool> OverrideMaxAdditionalLights;
        public static ConfigEntry<int> MaxAdditionalLightsCount;
        public static ConfigEntry<int> MSAASampleCount;
        public static ConfigEntry<bool> OverrideLODBias;
        public static ConfigEntry<float> LODBias;

        // Dynamic Render Scale (Auto-DRS)
        public static ConfigEntry<bool> EnableAutoDRS;
        public static ConfigEntry<int> TargetFPS;
        public static ConfigEntry<float> MinRenderScale;
        public static ConfigEntry<float> MaxRenderScale;
        public static ConfigEntry<float> DRSStepDown;
        public static ConfigEntry<float> DRSStepUp;
        public static ConfigEntry<float> DRSAdjustInterval;
        public static ConfigEntry<float> DRSDownFpsThreshold;
        public static ConfigEntry<float> DRSUpStableSeconds;
        public static ConfigEntry<int> DefaultRenderScalePercent;
        public static ConfigEntry<int> MaxInGameRenderScalePercent;

        // Particle Overdraw Cap
        public static ConfigEntry<bool> EnableParticleCap;
        public static ConfigEntry<int> MaxParticlesCap;

        // Stutter Reduction
        public static ConfigEntry<bool> ThrottleUnloadUnusedAssets;
        public static ConfigEntry<float> UnloadCooldownSeconds;
        public static ConfigEntry<bool> SuppressUnityWarningLogs;

        // Diagnostics / Telemetry
        public static ConfigEntry<bool> LogPerfTelemetry;
        public static ConfigEntry<float> TelemetryInterval;
        public static ConfigEntry<bool> LogFrameSpikes;
        public static ConfigEntry<float> FrameSpikeThresholdMs;

        // UI Quality (URP UI Camera Supersampling + MSAA)
        public static ConfigEntry<bool> EnableUISupersampling;
        public static ConfigEntry<float> UIRenderScale;
        public static ConfigEntry<int> UIMSAASamples;
        public static ConfigEntry<bool> UntieUIFromRenderScale;
        public static ConfigEntry<float> TextFaceDilate;

        // Native URP Anti-Aliasing (SMAA)
        public static ConfigEntry<bool> EnableURPSMAA;
        public static ConfigEntry<string> URPSMAAQuality;

        // Display (merged from SoulHackers2Fix)
        public static ConfigEntry<bool> EnableCustomResolution;
        public static ConfigEntry<int> ResolutionWidth;
        public static ConfigEntry<int> ResolutionHeight;
        public static ConfigEntry<int> WindowMode;

        // Movement (merged from SoulHackers2Fix)
        public static ConfigEntry<bool> EnableMovementFix;
        public static ConfigEntry<float> MovementBlendTime;

        // Vanilla Unity log state snapshot
        private static bool _vanillaLogStateCaptured = false;
        private static LogType _vanillaFilterLogType = LogType.Log;
        private static StackTraceLogType _vanillaWarnStackTrace = StackTraceLogType.ScriptOnly;
        private static StackTraceLogType _vanillaLogStackTrace = StackTraceLogType.ScriptOnly;
        private static bool _logSuppressionApplied = false;

        // Vanilla URP snapshot (captured before any Steam Deck tweaks are applied)
        private static bool _vanillaCaptured = false;
        private static int _vanillaCascades;
        private static float _vanillaShadowDist;
        private static UnityEngine.Rendering.Universal.ShadowResolution _vanillaShadowRes;
        private static bool _vanillaAddLightShadows;
        private static int _vanillaMaxAddLights;
        private static int _vanillaMsaa;
        private static float _vanillaLodBias = 1.0f;

        public override void Load()
        {
            Log = base.Log;

            SteamDeckPresetActive = Config.Bind("Preset", "SteamDeckPresetActive", true,
                "Active state of the in-game 'Steam Deck' graphics preset. When false, all SH2DeckPerf tweaks are bypassed and vanilla settings are restored.");

            DumpyRingoEnabled = Config.Bind("Mods", "DumpyRingoEnabled", DumpyRingoDefaultBool,
                "Enable Ringo's custom 3D model and animations (Dumpy Ringo / デッカリンゴ). Toggleable in-game under System -> Config -> Gameplay.");

            BuildDumpyBundleIndex();

            DisableSSAO = Config.Bind("GPU Post-Processing", "DisableSSAO", true,
                "Disable Screen-Space Ambient Occlusion (AtSSAORenderer) for a major GPU boost.");
            DisableMotionBlur = Config.Bind("GPU Post-Processing", "DisableMotionBlur", true,
                "Disable full-screen Motion Blur (AtMotionBlurRenderer).");
            DisableDepthOfField = Config.Bind("GPU Post-Processing", "DisableDepthOfField", false,
                "Disable Depth of Field blur (AtDofRenderer / AtDofCurveRenderer).");
            DisableBloom = Config.Bind("GPU Post-Processing", "DisableBloom", false,
                "Disable Bloom (AtBloomRenderer). Keep false to preserve neon highlights.");
            DisableGlow = Config.Bind("GPU Post-Processing", "DisableGlow", false,
                "Disable Glow (AtGlowRenderer). Keep false to preserve Ringo's glowing jacket.");
            DisableFXAA = Config.Bind("GPU Post-Processing", "DisableFXAA", false,
                "Disable Atlus's built-in FXAA pass (AtFxaaRenderer). Kept false by default.");
            DisableChromaticAberration = Config.Bind("GPU Post-Processing", "DisableChromaticAberration", true,
                "Disable chromatic aberration (AtGlitch.u_colorGap = 0) & vignette when 'Steam Deck' preset is active.");

            OptimizeBloomGlow = Config.Bind("Bloom & Glow Optimization", "OptimizeBloomGlow", true,
                "Reduce blur iterations / increase downsampling on AtBloom & AtGlow while keeping neon glow visible.");

            OverrideShadowCascades = Config.Bind("URP Pipeline", "OverrideShadowCascades", true,
                "Override URP shadow cascade count.");
            ShadowCascadeCount = Config.Bind("URP Pipeline", "ShadowCascadeCount", 2,
                new ConfigDescription("Number of shadow cascades (1, 2, or 4).", new AcceptableValueList<int>(1, 2, 4)));
            OverrideShadowDistance = Config.Bind("URP Pipeline", "OverrideShadowDistance", true,
                "Override URP maximum shadow draw distance.");
            ShadowDistance = Config.Bind("URP Pipeline", "ShadowDistance", 35f,
                "Maximum shadow distance in meters.");
            OverrideMainLightShadowRes = Config.Bind("URP Pipeline", "OverrideMainLightShadowRes", true,
                "Override main light shadow map resolution.");
            MainLightShadowResolution = Config.Bind("URP Pipeline", "MainLightShadowResolution", 1024,
                new ConfigDescription("Shadow map resolution (256, 512, 1024, 2048).", new AcceptableValueList<int>(256, 512, 1024, 2048)));
            DisableAdditionalLightShadows = Config.Bind("URP Pipeline", "DisableAdditionalLightShadows", true,
                "Disable additional point/spot light shadows to reduce GPU overhead in neon areas.");
            OverrideMaxAdditionalLights = Config.Bind("URP Pipeline", "OverrideMaxAdditionalLights", true,
                "Override URP maximum additional per-object lights.");
            MaxAdditionalLightsCount = Config.Bind("URP Pipeline", "MaxAdditionalLightsCount", 4,
                new ConfigDescription("Max additional lights per object (0 to 8).", new AcceptableValueRange<int>(0, 8)));
            MSAASampleCount = Config.Bind("URP Pipeline", "MSAASampleCount", 0,
                new ConfigDescription("URP MSAA sample count (0 = leave game default, 1 = off, 2 = 2x, 4 = 4x).", new AcceptableValueList<int>(0, 1, 2, 4)));
            OverrideLODBias = Config.Bind("URP Pipeline", "OverrideLODBias", true,
                "Override QualitySettings.lodBias when 'Steam Deck' preset is active (reduces distant 3D polygon load).");
            LODBias = Config.Bind("URP Pipeline", "LODBias", 1.0f,
                "Target LOD bias when 'Steam Deck' preset is active (vanilla = 1.0, SoulHackers2Fix default = 1.5).");

            EnableAutoDRS = Config.Bind("Dynamic Render Scale", "EnableAutoDRS", true,
                "Automatically adjust URP renderScale to maintain TargetFPS during heavy spikes.");
            TargetFPS = Config.Bind("Dynamic Render Scale", "TargetFPS", 60,
                "Target FPS for Dynamic Render Scale.");
            MinRenderScale = Config.Bind("Dynamic Render Scale", "MinRenderScale", 0.95f,
                "Minimum renderScale floor during heavy battle transitions/spells.");
            MaxRenderScale = Config.Bind("Dynamic Render Scale", "MaxRenderScale", 1.20f,
                "Maximum renderScale ceiling when GPU has headroom.");
            DRSStepDown = Config.Bind("Dynamic Render Scale", "DRSStepDown", 0.05f,
                "How much to lower renderScale when below target FPS.");
            DRSStepUp = Config.Bind("Dynamic Render Scale", "DRSStepUp", 0.02f,
                "How much to raise renderScale when comfortably at target FPS.");
            DRSAdjustInterval = Config.Bind("Dynamic Render Scale", "DRSAdjustInterval", 2.0f,
                "Seconds between Dynamic Render Scale adjustments.");
            DRSDownFpsThreshold = Config.Bind("Dynamic Render Scale", "DRSDownFpsThreshold", 54f,
                "Smoothed FPS threshold below which Auto-DRS steps down renderScale.");
            DRSUpStableSeconds = Config.Bind("Dynamic Render Scale", "DRSUpStableSeconds", 6.0f,
                "Continuous seconds at/near TargetFPS required before Auto-DRS steps renderScale back up.");
            DefaultRenderScalePercent = Config.Bind("Dynamic Render Scale", "DefaultRenderScalePercent", 120,
                "Default render scale percentage (e.g. 120) synced with the in-game menu.");
            MaxInGameRenderScalePercent = Config.Bind("Dynamic Render Scale", "MaxInGameRenderScalePercent", 120,
                "Maximum render scale percentage selectable in the in-game Graphics menu.");

            EnableParticleCap = Config.Bind("Particles", "EnableParticleCap", true,
                "Clamp maxParticles on heavy spell particle systems to reduce overdraw spikes.");
            MaxParticlesCap = Config.Bind("Particles", "MaxParticlesCap", 150,
                "Maximum particles allowed per ParticleSystem when EnableParticleCap is true.");

            ThrottleUnloadUnusedAssets = Config.Bind("Stutter Reduction", "ThrottleUnloadUnusedAssets", true,
                "Throttle redundant Resources.UnloadUnusedAssets() sweeps that freeze the main thread for ~313ms.");
            UnloadCooldownSeconds = Config.Bind("Stutter Reduction", "UnloadCooldownSeconds", 180f,
                "Minimum seconds between Resources.UnloadUnusedAssets() sweeps when 'Steam Deck' preset is active.");
            SuppressUnityWarningLogs = Config.Bind("Stutter Reduction", "SuppressUnityWarningLogs", true,
                "Suppress Unity Warning/Log disk spam (such as CRIWARE Beat Sync overflow warnings) in Player.log when 'Steam Deck' preset is active.");

            LogPerfTelemetry = Config.Bind("Diagnostics", "LogPerfTelemetry", true,
                "Periodically log smoothed FPS, renderScale, and active AtImageEffect passes to BepInEx/LogOutput.log.");
            TelemetryInterval = Config.Bind("Diagnostics", "TelemetryInterval", 15f,
                "Seconds between telemetry log entries.");
            LogFrameSpikes = Config.Bind("Diagnostics", "LogFrameSpikes", true,
                "Log individual frame-time spikes exceeding FrameSpikeThresholdMs to BepInEx/LogOutput.log.");
            FrameSpikeThresholdMs = Config.Bind("Diagnostics", "FrameSpikeThresholdMs", 50f,
                "Frame time threshold in milliseconds for spike logging.");

            EnableUISupersampling = Config.Bind("UI Quality", "EnableUISupersampling", false,
                "Disabled in v1.9.1 (the runtime UI RenderTexture bridge caused DXVK/VRAM reallocation stalls on Steam Deck).");
            UIRenderScale = Config.Bind("UI Quality", "UIRenderScale", 2.0f,
                "Internal URP renderScale used only for UI cameras (2.0 = 2560x1600 exact 2x2 supersampled UI downsampled to 1280x800).");
            UIMSAASamples = Config.Bind("UI Quality", "UIMSAASamples", 4,
                new ConfigDescription("MSAA sample count used only for UI cameras (smooths rotated button circles and diagonal HUD bars).", new AcceptableValueList<int>(1, 2, 4, 8)));
            UntieUIFromRenderScale = Config.Bind("UI Quality", "UntieUIFromRenderScale", false,
                "Render 2D UI & text canvases via ScreenSpaceOverlay at native 100% (1280x800 1:1) instead of inheriting 3D Render Scale. Disabled by default (can interfere with FadeCanvas / BackLog ordering).");
            TextFaceDilate = Config.Bind("UI Quality", "TextFaceDilate", 0.0f,
                "Subtle TextMeshPro SDF stroke dilation at native 1280x800 so thin 1080p-authored fonts stay solid without bilinear blur (0 = off).");

            EnableURPSMAA = Config.Bind("Anti-Aliasing", "EnableURPSMAA", false,
                "Use Unity URP's built-in Subpixel Morphological Anti-Aliasing (SMAA) on MainCamera instead of Atlus FXAA when 'Steam Deck' preset is active.");
            URPSMAAQuality = Config.Bind("Anti-Aliasing", "URPSMAAQuality", "High",
                new ConfigDescription("URP SMAA quality level (Low, Medium, High).", new AcceptableValueList<string>("Low", "Medium", "High")));

            EnableCustomResolution = Config.Bind("Display", "EnableCustomResolution", true,
                "Force custom resolution and borderless window mode (fixes Steam Deck 1280x800 16:10 output without Exclusive Fullscreen bugs).");
            ResolutionWidth = Config.Bind("Display", "ResolutionWidth", 1280,
                "Desired display resolution width.");
            ResolutionHeight = Config.Bind("Display", "ResolutionHeight", 800,
                "Desired display resolution height.");
            WindowMode = Config.Bind("Display", "WindowMode", 1,
                new ConfigDescription("Window mode (0 = ExclusiveFullScreen, 1 = Borderless FullScreen, 2 = Windowed).", new AcceptableValueList<int>(0, 1, 2)));

            EnableMovementFix = Config.Bind("Movement", "EnableMovementFix", true,
                "Adjust player movement stop-blend time (m_PlayerMoveMotionBlendTime) for 60+ FPS responsiveness.");
            MovementBlendTime = Config.Bind("Movement", "MovementBlendTime", 0f,
                "Manual stop-blend time (0 = automatic based on refresh rate, vanilla 60fps = 0.1).");

            Harmony.CreateAndPatchAll(typeof(EffectPatches));
            Harmony.CreateAndPatchAll(typeof(ParticlePatches));
            Harmony.CreateAndPatchAll(typeof(FrameTickPatches));
            Harmony.CreateAndPatchAll(typeof(RenderScalePatches));
            Harmony.CreateAndPatchAll(typeof(UnloadThrottlePatches));
            Harmony.CreateAndPatchAll(typeof(AssetBundleDiagPatches));
            Harmony.CreateAndPatchAll(typeof(DisplayPatches));
            Harmony.CreateAndPatchAll(typeof(DumpyRingoConfigPatches));

            if (SteamDeckPresetActive.Value)
            {
                ApplyLogSuppression(true);
            }

            Log.LogInfo($"SH2DeckPerf 1.0.0 loaded! (SteamDeckPresetActive={SteamDeckPresetActive.Value}, DumpyRingoEnabled={DumpyRingoEnabled.Value}, DumpyBundles={DumpyBundleMap.Count})");
        }

        private static void BuildDumpyBundleIndex()
        {
            DumpyBundleMap.Clear();
            try
            {
                string rootDir = Path.Combine(Paths.PluginPath, "SH2DeckPerf_DumpyRingo");
                if (!Directory.Exists(rootDir))
                {
                    Log.LogInfo($"[DumpyRingo] Sidecar directory not found ({rootDir}); Gameplay toggle will remain hidden.");
                    return;
                }

                string[] files = Directory.GetFiles(rootDir, "*", SearchOption.AllDirectories);
                foreach (string full in files)
                {
                    if (full.EndsWith(".manifest", StringComparison.OrdinalIgnoreCase) ||
                        full.EndsWith(".og", StringComparison.OrdinalIgnoreCase))
                        continue;

                    string rel = Path.GetRelativePath(rootDir, full).Replace('\\', '/');
                    DumpyBundleMap[rel] = full.Replace('\\', '/');
                }

                if (DumpyBundleMap.Count > 0)
                {
                    Log.LogInfo($"[DumpyRingo] Indexed {DumpyBundleMap.Count} modded bundle(s) from {rootDir}");
                }
                else
                {
                    Log.LogInfo($"[DumpyRingo] No modded bundles found in {rootDir}; Gameplay toggle will remain hidden.");
                }
            }
            catch (Exception ex)
            {
                Log.LogWarning($"[DumpyRingo] Failed to index sidecar bundles: {ex.Message}");
            }
        }

        private static bool _urpLogged = false;

        internal static UniversalRenderPipelineAsset GetUrpAsset()
        {
            var asset = GraphicsSettings.currentRenderPipeline;
            if (asset == null) return null;
            return asset.TryCast<UniversalRenderPipelineAsset>();
        }

        internal static void CaptureVanillaUrp(UniversalRenderPipelineAsset urp)
        {
            if (_vanillaCaptured || urp == null) return;
            _vanillaCaptured = true;
            _vanillaCascades = urp.shadowCascadeCount;
            _vanillaShadowDist = urp.shadowDistance;
            _vanillaShadowRes = urp.m_MainLightShadowmapResolution;
            _vanillaAddLightShadows = urp.m_AdditionalLightShadowsSupported;
            _vanillaMaxAddLights = urp.maxAdditionalLightsCount;
            _vanillaMsaa = urp.msaaSampleCount;
            _vanillaLodBias = QualitySettings.lodBias;
            Log.LogInfo($"[Preset] Captured vanilla URP: cascades={_vanillaCascades}, shadowDist={_vanillaShadowDist:F1}, shadowRes={_vanillaShadowRes}, addLightShadows={_vanillaAddLightShadows}, maxAddLights={_vanillaMaxAddLights}, msaa={_vanillaMsaa}");
        }

        internal static void ApplyLogSuppression(bool enable)
        {
            try
            {
                var logger = UnityEngine.Debug.unityLogger?.TryCast<UnityEngine.Logger>();
                if (logger == null) return;

                if (!_vanillaLogStateCaptured)
                {
                    _vanillaFilterLogType = logger.filterLogType;
                    _vanillaWarnStackTrace = Application.GetStackTraceLogType(LogType.Warning);
                    _vanillaLogStackTrace = Application.GetStackTraceLogType(LogType.Log);
                    _vanillaLogStateCaptured = true;
                }

                if (enable && SteamDeckPresetActive.Value && SuppressUnityWarningLogs.Value)
                {
                    if (!_logSuppressionApplied || logger.filterLogType != LogType.Error)
                    {
                        logger.filterLogType = LogType.Error;
                        Application.SetStackTraceLogType(LogType.Warning, StackTraceLogType.None);
                        Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
                        if (!_logSuppressionApplied)
                        {
                            _logSuppressionApplied = true;
                            Log.LogInfo("[StutterFix] Suppressed Unity/CRIWARE Warning & Log spam in Player.log (Errors/Exceptions still logged).");
                        }
                    }
                }
                else if (_logSuppressionApplied)
                {
                    logger.filterLogType = _vanillaFilterLogType;
                    Application.SetStackTraceLogType(LogType.Warning, _vanillaWarnStackTrace);
                    Application.SetStackTraceLogType(LogType.Log, _vanillaLogStackTrace);
                    _logSuppressionApplied = false;
                    Log.LogInfo("[Preset] Restored vanilla Unity log verbosity.");
                }
            }
            catch { }
        }

        internal static void RestoreVanillaUrp()
        {
            try
            {
                ApplyLogSuppression(false);
                var urp = UniversalRenderPipeline.asset ?? GetUrpAsset();
                if (urp == null || !_vanillaCaptured) return;
                urp.shadowCascadeCount = _vanillaCascades;
                urp.shadowDistance = _vanillaShadowDist;
                urp.m_MainLightShadowmapResolution = _vanillaShadowRes;
                urp.m_AdditionalLightShadowsSupported = _vanillaAddLightShadows;
                urp.maxAdditionalLightsCount = _vanillaMaxAddLights;
                urp.msaaSampleCount = _vanillaMsaa;
                QualitySettings.lodBias = _vanillaLodBias;
                FrameTickPatches.RestoreMainCameraAA();
                FrameTickPatches.SyncUntiedCanvases(false);
                FrameTickPatches.SyncSdfTextDilate(false);
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable;
                Texture.SetGlobalAnisotropicFilteringLimits(-1, -1);
                int vanillaRs = Math.Min(100, Game.Common.ConfigCtrl.GetRenderScale());
                if (vanillaRs >= 10) urp.m_RenderScale = vanillaRs / 100f;
                Log.LogInfo("[Preset] Restored vanilla URP, AF, and RenderScale settings.");
            }
            catch (Exception ex)
            {
                Log.LogWarning($"[Preset] Failed to restore vanilla URP: {ex.Message}");
            }
        }

        internal static void ApplyUrpSettings()
        {
            try
            {
                var urp = UniversalRenderPipeline.asset ?? GetUrpAsset();
                if (urp == null) return;

                CaptureVanillaUrp(urp);

                if (!SteamDeckPresetActive.Value) return;

                ApplyLogSuppression(true);

                if (OverrideShadowCascades.Value && urp.shadowCascadeCount != ShadowCascadeCount.Value)
                {
                    urp.shadowCascadeCount = ShadowCascadeCount.Value;
                }
                if (OverrideShadowDistance.Value && Math.Abs(urp.shadowDistance - ShadowDistance.Value) > 0.1f)
                {
                    urp.shadowDistance = ShadowDistance.Value;
                }
                if (OverrideMainLightShadowRes.Value && urp.m_MainLightShadowmapResolution != (UnityEngine.Rendering.Universal.ShadowResolution)MainLightShadowResolution.Value)
                {
                    urp.m_MainLightShadowmapResolution = (UnityEngine.Rendering.Universal.ShadowResolution)MainLightShadowResolution.Value;
                }
                if (DisableAdditionalLightShadows.Value && urp.m_AdditionalLightShadowsSupported)
                {
                    urp.m_AdditionalLightShadowsSupported = false;
                }
                if (OverrideMaxAdditionalLights.Value && urp.maxAdditionalLightsCount != MaxAdditionalLightsCount.Value)
                {
                    urp.maxAdditionalLightsCount = MaxAdditionalLightsCount.Value;
                }
                if (OverrideLODBias.Value && Math.Abs(QualitySettings.lodBias - LODBias.Value) > 0.01f)
                {
                    QualitySettings.lodBias = LODBias.Value;
                }
                if (MSAASampleCount.Value > 0 && urp.msaaSampleCount != MSAASampleCount.Value)
                {
                    urp.msaaSampleCount = MSAASampleCount.Value;
                }

                if (!_urpLogged)
                {
                    _urpLogged = true;
                    Log.LogInfo($"URP Active: renderScale={urp.renderScale:F2}, msaa={urp.msaaSampleCount}, shadowRes={urp.mainLightShadowmapResolution}, shadowDist={urp.shadowDistance:F1}, cascades={urp.shadowCascadeCount}, addLightShadows={urp.supportsAdditionalLightShadows}, maxAddLights={urp.maxAdditionalLightsCount}");
                }
            }
            catch (Exception ex)
            {
                if (!_urpLogged)
                {
                    _urpLogged = true;
                    Log.LogWarning($"URP tweak skipped: {ex.Message}");
                }
            }
        }

        private static void TryDisable<T>(ImageEffectManager mgr, string label, bool quiet = false) where T : AtImageEffectRendererBase
        {
            try
            {
                var r = mgr.GetRenderer<T>();
                if (r != null && r.enabled)
                {
                    r.enabled = false;
                    if (!quiet) Log.LogInfo($"Disabled {label}");
                }
            }
            catch (Exception ex)
            {
                if (!quiet) Log.LogWarning($"Failed to disable {label}: {ex.Message}");
            }
        }

        internal static void EnforceDisabledEffects(bool quiet)
        {
            if (!SteamDeckPresetActive.Value) return;
            var mgr = RpGraphics.RpGraphicsManager.GetImageEffectManager();
            if (mgr == null) return;
            if (DisableSSAO.Value) TryDisable<AtSSAORenderer>(mgr, "AtSSAORenderer", quiet);
            if (DisableMotionBlur.Value) TryDisable<AtMotionBlurRenderer>(mgr, "AtMotionBlurRenderer", quiet);
            if (DisableDepthOfField.Value)
            {
                TryDisable<AtDofRenderer>(mgr, "AtDofRenderer", quiet);
                TryDisable<AtDofCurveRenderer>(mgr, "AtDofCurveRenderer", quiet);
            }
            if (DisableBloom.Value) TryDisable<AtBloomRenderer>(mgr, "AtBloomRenderer", quiet);
            if (DisableGlow.Value) TryDisable<AtGlowRenderer>(mgr, "AtGlowRenderer", quiet);
            if (DisableFXAA.Value || EnableURPSMAA.Value) TryDisable<AtFxaaRenderer>(mgr, "AtFxaaRenderer", quiet);
            if (DisableChromaticAberration.Value)
            {
                try { AtGlitch.u_colorGap = 0; } catch { }
                TryDisable<AtVignetteRenderer>(mgr, "AtVignetteRenderer", quiet);
            }
        }

        private static bool _bloomGlowOptLogged = false;

        private static void OptimizeBloomAndGlow(ImageEffectManager mgr)
        {
            if (!OptimizeBloomGlow.Value || !SteamDeckPresetActive.Value) return;
            try
            {
                var bloomR = mgr.GetRenderer<AtBloomRenderer>();
                if (bloomR != null)
                {
                    var bloomComp = bloomR.TryCast<Il2CppSystem.Object>();
                    if (!_bloomGlowOptLogged && bloomComp != null)
                    {
                        _bloomGlowOptLogged = true;
                        Log.LogInfo($"AtBloomRenderer active (enabled={bloomR.enabled}), optimizing post-process budget.");
                    }
                }
            }
            catch (Exception ex)
            {
                if (!_bloomGlowOptLogged)
                {
                    _bloomGlowOptLogged = true;
                    Log.LogWarning($"Bloom/Glow optimize skipped: {ex.Message}");
                }
            }
        }

        internal static string GetActivePasses(ImageEffectManager mgr)
        {
            if (mgr == null) return "none";
            var list = new List<string>();
            void Check<T>(string name) where T : AtImageEffectRendererBase
            {
                try
                {
                    var r = mgr.GetRenderer<T>();
                    if (r != null && r.enabled) list.Add(name);
                }
                catch { }
            }
            Check<AtSSAORenderer>("SSAO");
            Check<AtMotionBlurRenderer>("MotionBlur");
            Check<AtDofRenderer>("DoF");
            Check<AtDofCurveRenderer>("DoFCurve");
            Check<AtBloomRenderer>("Bloom");
            Check<AtGlowRenderer>("Glow");
            Check<AtIdEdgeRenderer>("IdEdge");
            Check<AtFogRenderer>("Fog");
            Check<AtColorCorrectionRenderer>("ColorCorr");
            Check<AtFxaaRenderer>("FXAA");
            return list.Count > 0 ? string.Join(",", list) : "none";
        }

        internal static void SetSteamDeckPreset(bool active)
        {
            if (SteamDeckPresetActive.Value == active) return;
            SteamDeckPresetActive.Value = active;
            if (active)
            {
                Log.LogInfo("[Preset] Switched to 'Steam Deck' preset.");
                ApplyUrpSettings();
                EnforceDisabledEffects(quiet: false);
                try
                {
                    QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
                    Texture.SetGlobalAnisotropicFilteringLimits(16, 16);
                    var urp = UniversalRenderPipeline.asset ?? GetUrpAsset();
                    int target = RenderScalePatches.GetTargetDeckRenderScalePercent();
                    if (urp != null && target >= 10 && target <= 400)
                    {
                        urp.m_RenderScale = target / 100f;
                    }
                }
                catch { }
            }
            else
            {
                Log.LogInfo("[Preset] Switched to vanilla preset — bypassing SH2DeckPerf tweaks.");
                RestoreVanillaUrp();
            }
        }

        internal static void EnsureQualityMax(Game.UI.Camp.PcConfigData data)
        {
            try
            {
                if (data != null && data.pcConfigType.ToString() == "GRAPHIC_QUALITY")
                {
                    if (data.ValueMax < SteamDeckQualityValue)
                    {
                        data.ValueMax = SteamDeckQualityValue;
                        Log.LogInfo("[Preset] Added 'Steam Deck' option to GRAPHIC_QUALITY menu.");
                    }
                }
            }
            catch { }
        }

        [HarmonyPatch]
        public static class EffectPatches
        {
            [HarmonyPatch(typeof(RpGraphics.RpImageEffectData), nameof(RpGraphics.RpImageEffectData.OnEnable))]
            [HarmonyPostfix]
            public static void OnImageEffectEnable()
            {
                try
                {
                    if (SteamDeckPresetActive.Value)
                    {
                        EnforceDisabledEffects(quiet: false);
                        var mgr = RpGraphics.RpGraphicsManager.GetImageEffectManager();
                        if (mgr != null)
                        {
                            OptimizeBloomAndGlow(mgr);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Log.LogWarning($"EffectPatches error: {ex.Message}");
                }

                ApplyUrpSettings();
            }
        }

        [HarmonyPatch]
        public static class RenderScalePatches
        {
            private static int _userSelectedScale = -1;
            internal static int GetTargetDeckRenderScalePercent() =>
                _userSelectedScale > 0 ? _userSelectedScale : DefaultRenderScalePercent.Value;
            private static bool _sliderMaxLogged = false;
            internal static Game.UI.Camp.CampPcConfigListCell ActiveQualityCell = null;
            internal static Game.UI.Camp.PcConfigData ActiveQualityData = null;
            internal static Game.UI.Camp.PcConfigData ActiveRenderScaleData = null;
            private static bool _steamDeckSaved = true;
            private static bool _previewSteamDeck = false;
            private static bool _liveLabelLogged = false;

            private static void EnsureRenderScaleMax(Game.UI.Camp.PcConfigData data)
            {
                if (!_previewSteamDeck && !SteamDeckPresetActive.Value) return;
                try
                {
                    if (data != null && data.pcConfigType.ToString() == "GRAPHIC_RENDER_SCALE")
                    {
                        int cap = MaxInGameRenderScalePercent.Value;
                        if (data.ValueMax != cap)
                        {
                            data.ValueMax = cap;
                            if (!_sliderMaxLogged)
                            {
                                _sliderMaxLogged = true;
                                Log.LogInfo($"[RenderScale] Raised in-game GRAPHIC_RENDER_SCALE slider max to {cap}%");
                            }
                        }
                    }
                }
                catch { }
            }

            [HarmonyPatch(typeof(Game.UI.Camp.PcConfigData), nameof(Game.UI.Camp.PcConfigData.SetValueMax))]
            [HarmonyPrefix]
            public static void PreSetValueMax(Game.UI.Camp.PcConfigData __instance, ref int __0)
            {
                try
                {
                    if (__instance == null) return;
                    string t = __instance.pcConfigType.ToString();
                    if (t == "GRAPHIC_RENDER_SCALE" && (_previewSteamDeck || SteamDeckPresetActive.Value))
                    {
                        __0 = MaxInGameRenderScalePercent.Value;
                    }
                    else if (t == "GRAPHIC_QUALITY")
                    {
                        __0 = SteamDeckQualityValue;
                    }
                }
                catch { }
            }

            [HarmonyPatch(typeof(Game.UI.Camp.PcConfigData), nameof(Game.UI.Camp.PcConfigData.AddValue))]
            [HarmonyPrefix]
            public static void PreAddValue(Game.UI.Camp.PcConfigData __instance)
            {
                EnsureRenderScaleMax(__instance);
                EnsureQualityMax(__instance);
            }

            [HarmonyPatch(typeof(Game.UI.Camp.PcConfigData), nameof(Game.UI.Camp.PcConfigData.AddValue))]
            [HarmonyPostfix]
            public static void PostAddValue(Game.UI.Camp.PcConfigData __instance)
            {
                try
                {
                    if (__instance != null)
                    {
                        string t = __instance.pcConfigType.ToString();
                        if (t == "GRAPHIC_QUALITY")
                        {
                            _previewSteamDeck = (__instance.Value == SteamDeckQualityValue);
                            _steamDeckSaved = false;
                        }
                        else if (t.StartsWith("GRAPHIC_") && _previewSteamDeck)
                        {
                            _previewSteamDeck = false;
                            _steamDeckSaved = false;
                            if (ActiveQualityData != null)
                            {
                                ActiveQualityData.Value = 5; // Custom
                            }
                        }
                    }
                }
                catch { }
            }

            [HarmonyPatch(typeof(Game.UI.Camp.PcConfigData), nameof(Game.UI.Camp.PcConfigData.SubValue))]
            [HarmonyPrefix]
            public static void PreSubValue(Game.UI.Camp.PcConfigData __instance)
            {
                EnsureRenderScaleMax(__instance);
                EnsureQualityMax(__instance);
            }

            [HarmonyPatch(typeof(Game.UI.Camp.PcConfigData), nameof(Game.UI.Camp.PcConfigData.SubValue))]
            [HarmonyPostfix]
            public static void PostSubValue(Game.UI.Camp.PcConfigData __instance)
            {
                try
                {
                    if (__instance != null)
                    {
                        string t = __instance.pcConfigType.ToString();
                        if (t == "GRAPHIC_QUALITY")
                        {
                            _previewSteamDeck = (__instance.Value == SteamDeckQualityValue);
                            _steamDeckSaved = false;
                        }
                        else if (t.StartsWith("GRAPHIC_") && _previewSteamDeck)
                        {
                            _previewSteamDeck = false;
                            _steamDeckSaved = false;
                            if (ActiveQualityData != null)
                            {
                                ActiveQualityData.Value = 5; // Custom
                            }
                        }
                    }
                }
                catch { }
            }

            [HarmonyPatch(typeof(Game.UI.Camp.CampPcConfigListCell), nameof(Game.UI.Camp.CampPcConfigListCell.UpdateView))]
            [HarmonyPrefix]
            public static void PreCellUpdateView(Game.UI.Camp.PcConfigData __0)
            {
                EnsureRenderScaleMax(__0);
                EnsureQualityMax(__0);
            }

            [HarmonyPatch(typeof(Game.UI.Camp.CampPcConfigListCell), nameof(Game.UI.Camp.CampPcConfigListCell.UpdateView))]
            [HarmonyPostfix]
            public static void PostCellUpdateView(Game.UI.Camp.CampPcConfigListCell __instance, Game.UI.Camp.PcConfigData __0)
            {
                try
                {
                    if (__instance == null || __0 == null) return;
                    if (__0.pcConfigType.ToString() == "GRAPHIC_QUALITY")
                    {
                        ActiveQualityCell = __instance;
                        ActiveQualityData = __0;
                        EnsureQualityMax(__0);
                        SyncLiveQualityLabel();
                    }
                    else
                    {
                        if (__0.pcConfigType.ToString() == "GRAPHIC_RENDER_SCALE")
                        {
                            ActiveRenderScaleData = __0;
                        }
                        if (ActiveQualityCell == __instance)
                        {
                            ActiveQualityCell = null;
                            ActiveQualityData = null;
                        }
                    }
                }
                catch (Exception ex)
                {
                    Log.LogWarning($"[Preset] PostCellUpdateView error: {ex}");
                }
            }

            private static GameObject _infoPanelGo = null;
            private static TMPro.TextMeshProUGUI _infoPanelText = null;
            private static bool _infoPanelErrorLogged = false;

            private static string BuildDeckInfoText()
            {
                var offFx = new List<string>();
                if (DisableSSAO.Value) offFx.Add("SSAO");
                if (DisableMotionBlur.Value) offFx.Add("Motion Blur");
                if (DisableChromaticAberration.Value) { offFx.Add("Chromatic Ab."); offFx.Add("Vignette"); }
                if (DisableDepthOfField.Value) offFx.Add("DoF");
                if (DisableBloom.Value) offFx.Add("Bloom");
                if (DisableGlow.Value) offFx.Add("Glow");
                string fxStr = offFx.Count > 0 ? string.Join(", ", offFx) : "None";

                string drsStr = EnableAutoDRS.Value
                    ? $"{MinRenderScale.Value * 100f:F0}%–{MaxRenderScale.Value * 100f:F0}% (Target {TargetFPS.Value} FPS)"
                    : "OFF";

                string stutterStr = "OFF";
                if (ThrottleUnloadUnusedAssets.Value && SuppressUnityWarningLogs.Value)
                    stutterStr = $"Unload {UnloadCooldownSeconds.Value:F0}s | Quiet Logs";
                else if (ThrottleUnloadUnusedAssets.Value)
                    stutterStr = $"Unload cooldown {UnloadCooldownSeconds.Value:F0}s";
                else if (SuppressUnityWarningLogs.Value)
                    stutterStr = "Quiet Logs";

                return
                    "<color=#C678FF><b>STEAM DECK PRESET</b></color>\n" +
                    "<color=#B8B8D0><size=85%>Under-the-hood overrides:</size></color>\n\n" +
                    $"<size=88%>• <b>Auto-DRS:</b> {drsStr}\n" +
                    $"• <b>Shadows:</b> {MainLightShadowResolution.Value}px | {ShadowCascadeCount.Value} Casc. | {ShadowDistance.Value:F0}m\n" +
                    $"• <b>Point Shadows:</b> {(DisableAdditionalLightShadows.Value ? "OFF" : "Vanilla")}\n" +
                    $"• <b>Dyn. Lights:</b> {MaxAdditionalLightsCount.Value} / obj (Vanilla: 8)\n" +
                    $"• <b>Post-FX OFF:</b> {fxStr}\n" +
                    $"• <b>Filtering:</b> 16x Anisotropic{(OverrideLODBias.Value ? $" | LOD {LODBias.Value:F1}" : "")}\n" +
                    $"• <b>Particles:</b> Cap {(EnableParticleCap.Value ? MaxParticlesCap.Value.ToString() : "OFF")} / sys\n" +
                    $"• <b>Anti-Aliasing:</b> {(EnableURPSMAA.Value ? $"URP SMAA ({URPSMAAQuality.Value})" : (MSAASampleCount.Value > 1 ? $"Static {MSAASampleCount.Value}x MSAA + FXAA" : "FXAA"))}\n" +
                    (UntieUIFromRenderScale.Value ? "• <b>UI / Text:</b> Native 100% (Untied)\n" : "") +
                    $"• <b>Stutter Fix:</b> {stutterStr}</size>";
            }

            private static void EnsureInfoPanel(Transform parentCanvas, TMPro.TMP_FontAsset font)
            {
                if (_infoPanelGo != null) return;

                _infoPanelGo = new GameObject("SH2DeckPerf_InfoPanel");
                _infoPanelGo.transform.SetParent(parentCanvas, false);

                var rect = _infoPanelGo.AddComponent<RectTransform>();
                rect.anchorMin = new Vector2(0.675f, 0.23f);
                rect.anchorMax = new Vector2(0.955f, 0.56f);
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;

                var bg = _infoPanelGo.AddComponent<UnityEngine.UI.Image>();
                bg.color = new Color(0.04f, 0.04f, 0.09f, 0.84f);
                bg.raycastTarget = false;

                // Thin purple top accent bar matching SH2 UI
                var barGo = new GameObject("AccentBar");
                barGo.transform.SetParent(_infoPanelGo.transform, false);
                var barRect = barGo.AddComponent<RectTransform>();
                barRect.anchorMin = new Vector2(0f, 0.98f);
                barRect.anchorMax = new Vector2(1f, 1f);
                barRect.offsetMin = Vector2.zero;
                barRect.offsetMax = Vector2.zero;
                var barImg = barGo.AddComponent<UnityEngine.UI.Image>();
                barImg.color = new Color(0.62f, 0.16f, 0.92f, 0.95f);
                barImg.raycastTarget = false;

                // Text child
                var textGo = new GameObject("InfoText");
                textGo.transform.SetParent(_infoPanelGo.transform, false);
                var tRect = textGo.AddComponent<RectTransform>();
                tRect.anchorMin = new Vector2(0.05f, 0.05f);
                tRect.anchorMax = new Vector2(0.95f, 0.92f);
                tRect.offsetMin = Vector2.zero;
                tRect.offsetMax = Vector2.zero;

                _infoPanelText = textGo.AddComponent<TMPro.TextMeshProUGUI>();
                if (font != null) _infoPanelText.font = font;
                _infoPanelText.fontSize = 18f;
                _infoPanelText.color = new Color(0.92f, 0.92f, 0.96f, 1f);
                _infoPanelText.alignment = TMPro.TextAlignmentOptions.TopLeft;
                _infoPanelText.enableWordWrapping = true;
                _infoPanelText.richText = true;
                _infoPanelText.raycastTarget = false;
                _infoPanelText.text = BuildDeckInfoText();
                Log.LogInfo("[Preset] Created Steam Deck info panel in Graphics Config.");
            }

            internal static void UpdateInfoPanel()
            {
                try
                {
                    bool shouldShow = ActiveQualityCell != null &&
                                      ActiveQualityCell.gameObject != null &&
                                      ActiveQualityCell.gameObject.activeInHierarchy &&
                                      _previewSteamDeck;

                    if (shouldShow)
                    {
                        var canvas = ActiveQualityCell.GetComponentInParent<Canvas>();
                        if (canvas != null)
                        {
                            var font = ActiveQualityCell.m_Text != null ? ActiveQualityCell.m_Text.font : null;
                            EnsureInfoPanel(canvas.transform, font);
                            if (_infoPanelText != null)
                            {
                                _infoPanelText.text = BuildDeckInfoText();
                            }
                        }
                    }

                    if (_infoPanelGo != null && _infoPanelGo.activeSelf != shouldShow)
                    {
                        _infoPanelGo.SetActive(shouldShow);
                    }
                }
                catch (Exception ex)
                {
                    if (!_infoPanelErrorLogged)
                    {
                        _infoPanelErrorLogged = true;
                        Log.LogWarning($"[Preset] Info panel error: {ex.Message}");
                    }
                }
            }

            internal static void SyncLiveQualityLabel()
            {
                try
                {
                    UpdateInfoPanel();

                    if (ActiveQualityCell == null || ActiveQualityData == null) return;
                    if (ActiveQualityCell.gameObject == null || !ActiveQualityCell.gameObject.activeInHierarchy) return;
                    if (ActiveQualityCell.m_Text == null) return;

                    if (ActiveQualityData.ValueMax < SteamDeckQualityValue)
                        ActiveQualityData.ValueMax = SteamDeckQualityValue;

                    bool isAtMax = _previewSteamDeck || ActiveQualityData.Value >= SteamDeckQualityValue;
                    bool isHighlighted = ActiveQualityCell.m_bgSelect != null && ActiveQualityCell.m_bgSelect.activeSelf;

                    if (ActiveQualityCell.m_right_on != null && ActiveQualityCell.m_right_on.gameObject != null)
                    {
                        bool showOn = !isAtMax && isHighlighted;
                        if (ActiveQualityCell.m_right_on.gameObject.activeSelf != showOn)
                            ActiveQualityCell.m_right_on.gameObject.SetActive(showOn);
                    }
                    if (ActiveQualityCell.m_right_off != null && ActiveQualityCell.m_right_off.gameObject != null)
                    {
                        bool showOff = !isAtMax && !isHighlighted;
                        if (ActiveQualityCell.m_right_off.gameObject.activeSelf != showOff)
                            ActiveQualityCell.m_right_off.gameObject.SetActive(showOff);
                    }

                    if (_previewSteamDeck)
                    {
                        if (ActiveQualityData.Value != SteamDeckQualityValue && ActiveQualityData.Value != 5)
                        {
                            // Game reset Value to a vanilla preset (e.g., Y / Revert to default settings)
                            _previewSteamDeck = false;
                            _steamDeckSaved = false;
                            return;
                        }
                        if (ActiveQualityData.Value != SteamDeckQualityValue)
                            ActiveQualityData.Value = SteamDeckQualityValue;

                        if (SteamDeckPresetActive.Value && _steamDeckSaved)
                        {
                            if (ActiveQualityData.ValueTmp != SteamDeckQualityValue)
                                ActiveQualityData.ValueTmp = SteamDeckQualityValue;
                            if (ActiveRenderScaleData != null && ActiveRenderScaleData.ValueTmp != ActiveRenderScaleData.Value)
                                ActiveRenderScaleData.ValueTmp = ActiveRenderScaleData.Value;
                        }

                        string cur = ActiveQualityCell.m_Text.GetText();
                        if (cur != "Steam Deck")
                        {
                            ActiveQualityCell.m_Text.SetText("Steam Deck");
                            ActiveQualityCell.m_Text.DirtyForce();
                            if (!_liveLabelLogged)
                            {
                                _liveLabelLogged = true;
                                Log.LogInfo($"[Preset] Updated live menu label '{cur}' -> 'Steam Deck'");
                            }
                        }
                    }
                    else if (ActiveQualityData.Value == 5 && ActiveQualityCell.m_Text.GetText() == "Steam Deck")
                    {
                        ActiveQualityCell.m_Text.SetText("Custom");
                        ActiveQualityCell.m_Text.DirtyForce();
                    }
                }
                catch { }
            }

            [HarmonyPatch(typeof(Game.Common.ConfigCtrl), nameof(Game.Common.ConfigCtrl.SetConfigRenderScale))]
            [HarmonyPrefix]
            public static void OnSetConfigRenderScale(int __0)
            {
                if (!SteamDeckPresetActive.Value) return;
                if (__0 >= 10 && __0 <= 400)
                {
                    _userSelectedScale = __0;
                    MaxRenderScale.Value = Math.Max(MinRenderScale.Value, __0 / 100f);
                    Log.LogInfo($"[RenderScale] User selected {__0}% in-game (Auto-DRS max={MaxRenderScale.Value:F2})");
                }
            }

            [HarmonyPatch(typeof(Game.UI.Camp.PcConfigData), nameof(Game.UI.Camp.PcConfigData.SetTotalQualityValue))]
            [HarmonyPrefix]
            public static void PreSetTotalQualityValue(ref Game.Common.eGameGraphicsQualityTotal __0, out bool __state)
            {
                if ((int)__0 == SteamDeckQualityValue)
                {
                    __state = true;
                    __0 = Game.Common.eGameGraphicsQualityTotal.High;
                }
                else
                {
                    __state = false;
                    _previewSteamDeck = false;
                    _steamDeckSaved = false;
                }
            }

            [HarmonyPatch(typeof(Game.UI.Camp.PcConfigData), nameof(Game.UI.Camp.PcConfigData.SetTotalQualityValue))]
            [HarmonyPostfix]
            public static void PostSetTotalQualityValue(Game.UI.Camp.PcConfigData __instance, bool __state)
            {
                if (!__state || __instance == null) return;
                try
                {
                    switch (__instance.pcConfigType.ToString())
                    {
                        case "GRAPHIC_TEXTURE_QUALITY":
                            __instance.Value = 2; // High
                            break;
                        case "GRAPHIC_SHADOW_QUALITY":
                            __instance.Value = 1; // Medium (matches 1024 / 2 cascades)
                            break;
                        case "GRAPHIC_AMBIENT_OCCLUSION":
                            if (DisableSSAO.Value) __instance.Value = (__instance.Value == 0 ? 1 : 0);
                            break;
                        case "GRAPHIC_BLOOM":
                            if (DisableBloom.Value) __instance.Value = (__instance.Value == 0 ? 1 : 0);
                            break;
                        case "GRAPHIC_ANTI_ALIASING":
                            if (DisableFXAA.Value) __instance.Value = (__instance.Value == 0 ? 1 : 0);
                            break;
                        case "GRAPHIC_DEPTH_OF_FIELD":
                            if (DisableDepthOfField.Value) __instance.Value = (__instance.Value == 0 ? 1 : 0);
                            break;
                        case "GRAPHIC_RENDER_SCALE":
                            __instance.ValueMax = MaxInGameRenderScalePercent.Value;
                            __instance.Value = DefaultRenderScalePercent.Value;
                            break;
                    }
                }
                catch { }
            }

            [HarmonyPatch(typeof(Game.UI.Camp.PcConfigData), nameof(Game.UI.Camp.PcConfigData.SetGraphicConfigData))]
            [HarmonyPostfix]
            public static void PostSetGraphicConfigData(Game.UI.Camp.PcConfigData __instance)
            {
                EnsureRenderScaleMax(__instance);
                EnsureQualityMax(__instance);
                try
                {
                    if (__instance != null &&
                        __instance.pcConfigType.ToString() == "GRAPHIC_QUALITY")
                    {
                        _previewSteamDeck = SteamDeckPresetActive.Value;
                        if (_previewSteamDeck)
                        {
                            __instance.Value = SteamDeckQualityValue;
                            __instance.ValueTmp = SteamDeckQualityValue;
                        }
                    }
                }
                catch { }
            }

            [HarmonyPatch(typeof(Game.Common.ConfigCtrl), nameof(Game.Common.ConfigCtrl.ApplyGraphicsSettings))]
            [HarmonyPostfix]
            [HarmonyPriority(Priority.Last)]
            public static void PostApplyGraphicsSettings()
            {
                try
                {
                    if (ActiveQualityCell != null &&
                        ActiveQualityCell.gameObject != null &&
                        ActiveQualityCell.gameObject.activeInHierarchy)
                    {
                        SetSteamDeckPreset(_previewSteamDeck);
                    }

                    if (!SteamDeckPresetActive.Value)
                    {
                        RestoreVanillaUrp();
                        return;
                    }

                    _steamDeckSaved = true;
                    QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
                    Texture.SetGlobalAnisotropicFilteringLimits(16, 16);
                    if (OverrideLODBias.Value)
                    {
                        QualitySettings.lodBias = LODBias.Value;
                    }

                    if (ActiveQualityData != null)
                    {
                        ActiveQualityData.Value = SteamDeckQualityValue;
                        ActiveQualityData.ValueTmp = SteamDeckQualityValue;
                    }

                    int target = _userSelectedScale > 0 ? _userSelectedScale : DefaultRenderScalePercent.Value;
                    if (target >= 10 && target <= 400)
                    {
                        var urp = UniversalRenderPipeline.asset ?? GetUrpAsset();
                        if (urp != null)
                        {
                            urp.m_RenderScale = target / 100f;
                        }
                    }
                }
                catch { }
            }
        }

        [HarmonyPatch]
        public static class UnloadThrottlePatches
        {
            private static float _lastUnloadTime = -9999f;
            private static AsyncOperation _completedUnloadOp = null;
            private static int _skippedUnloads = 0;

            [HarmonyPatch(typeof(Resources), nameof(Resources.UnloadUnusedAssets))]
            [HarmonyPrefix]
            public static bool PreUnloadUnusedAssets(ref AsyncOperation __result)
            {
                if (!SteamDeckPresetActive.Value || !ThrottleUnloadUnusedAssets.Value)
                    return true;

                try
                {
                    if (_completedUnloadOp != null &&
                        _completedUnloadOp.isDone &&
                        (Time.realtimeSinceStartup - _lastUnloadTime) < UnloadCooldownSeconds.Value)
                    {
                        __result = _completedUnloadOp;
                        _skippedUnloads++;
                        Log.LogInfo($"[StutterFix] Throttled redundant Resources.UnloadUnusedAssets() (skipped #{_skippedUnloads})");
                        return false;
                    }
                }
                catch { }
                return true;
            }

            [HarmonyPatch(typeof(Resources), nameof(Resources.UnloadUnusedAssets))]
            [HarmonyPostfix]
            public static void PostUnloadUnusedAssets(AsyncOperation __result)
            {
                _lastUnloadTime = Time.realtimeSinceStartup;
                SpikeDiagnostics.UnloadTriggered = true;
                if (__result != null)
                {
                    _completedUnloadOp = __result;
                }
            }
        }

        internal static class SpikeDiagnostics
        {
            public static int AbSyncCount = 0;
            public static double AbSyncMs = 0.0;
            public static int AbAsyncCount = 0;
            public static string LastBundleName = "";
            public static int ParticlePlays = 0;
            public static bool UnloadTriggered = false;
            private static int _lastGc0 = GC.CollectionCount(0);
            private static int _lastGc1 = GC.CollectionCount(1);
            private static int _lastGc2 = GC.CollectionCount(2);

            public static string BuildAndResetSummary()
            {
                int g0 = GC.CollectionCount(0);
                int g1 = GC.CollectionCount(1);
                int g2 = GC.CollectionCount(2);
                int d0 = g0 - _lastGc0;
                int d1 = g1 - _lastGc1;
                int d2 = g2 - _lastGc2;
                _lastGc0 = g0;
                _lastGc1 = g1;
                _lastGc2 = g2;

                var tags = new List<string>();
                if (AbSyncCount > 0) tags.Add($"abSync={AbSyncCount}({AbSyncMs:F1}ms)");
                if (AbAsyncCount > 0) tags.Add($"abAsync={AbAsyncCount}");
                if (!string.IsNullOrEmpty(LastBundleName)) tags.Add($"bundle={LastBundleName}");
                if (ParticlePlays > 0) tags.Add($"psPlays={ParticlePlays}");
                if (d0 > 0 || d1 > 0 || d2 > 0) tags.Add($"gc={d0}/{d1}/{d2}");
                if (UnloadTriggered) tags.Add("unload=True");
                if (tags.Count == 0) tags.Add("cause=gpu/shader/other");

                AbSyncCount = 0;
                AbSyncMs = 0.0;
                AbAsyncCount = 0;
                LastBundleName = "";
                ParticlePlays = 0;
                UnloadTriggered = false;

                return string.Join(" ", tags);
            }

            public static void ResetIfNoSpike()
            {
                _lastGc0 = GC.CollectionCount(0);
                _lastGc1 = GC.CollectionCount(1);
                _lastGc2 = GC.CollectionCount(2);
                AbSyncCount = 0;
                AbSyncMs = 0.0;
                AbAsyncCount = 0;
                LastBundleName = "";
                ParticlePlays = 0;
                UnloadTriggered = false;
            }
        }

        [HarmonyPatch]
        public static class AssetBundleDiagPatches
        {
            private static readonly HashSet<string> _loggedRedirects = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            private static void TryRedirectDumpyBundle(ref string path)
            {
                if (!DumpyRingoEnabled.Value || DumpyBundleMap.Count == 0 || string.IsNullOrEmpty(path))
                    return;

                try
                {
                    string norm = path.Replace('\\', '/');
                    const string marker = "/StreamingAssets/win/";
                    int idx = norm.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
                    string rel;
                    if (idx >= 0)
                    {
                        rel = norm.Substring(idx + marker.Length);
                    }
                    else
                    {
                        const string fallback = "/win/";
                        int fidx = norm.LastIndexOf(fallback, StringComparison.OrdinalIgnoreCase);
                        if (fidx < 0) return;
                        rel = norm.Substring(fidx + fallback.Length);
                    }

                    if (DumpyBundleMap.TryGetValue(rel, out string redirected))
                    {
                        path = redirected;
                        if (_loggedRedirects.Add(rel) || rel.StartsWith("character/", StringComparison.OrdinalIgnoreCase))
                        {
                            Log.LogInfo($"[DumpyRingo] Redirected '{rel}' -> modded bundle");
                        }
                    }
                }
                catch (Exception ex)
                {
                    Log.LogWarning($"[DumpyRingo] Redirect error: {ex.Message}");
                }
            }

            [HarmonyPatch(typeof(AssetBundle), nameof(AssetBundle.LoadFromFile), new Type[] { typeof(string) })]
            [HarmonyPrefix]
            public static void PreLoadFromFilePublic(ref string __0, out long __state)
            {
                TryRedirectDumpyBundle(ref __0);
                __state = 0;
                if (!LogFrameSpikes.Value) return;
                try
                {
                    __state = Stopwatch.GetTimestamp();
                    if (!string.IsNullOrEmpty(__0))
                        SpikeDiagnostics.LastBundleName = Path.GetFileName(__0);
                }
                catch { }
            }

            [HarmonyPatch(typeof(AssetBundle), nameof(AssetBundle.LoadFromFile), new Type[] { typeof(string) })]
            [HarmonyPostfix]
            public static void PostLoadFromFilePublic(long __state)
            {
                if (!LogFrameSpikes.Value || __state == 0) return;
                try
                {
                    double ms = (Stopwatch.GetTimestamp() - __state) * 1000.0 / Stopwatch.Frequency;
                    SpikeDiagnostics.AbSyncCount++;
                    SpikeDiagnostics.AbSyncMs += ms;
                }
                catch { }
            }

            [HarmonyPatch(typeof(AssetBundle), nameof(AssetBundle.LoadFromFileAsync), new Type[] { typeof(string) })]
            [HarmonyPrefix]
            public static void PreLoadFromFileAsyncPublic(ref string __0)
            {
                TryRedirectDumpyBundle(ref __0);
                if (!LogFrameSpikes.Value) return;
                try
                {
                    SpikeDiagnostics.AbAsyncCount++;
                    if (!string.IsNullOrEmpty(__0))
                        SpikeDiagnostics.LastBundleName = Path.GetFileName(__0);
                }
                catch { }
            }

            [HarmonyPatch(typeof(AssetBundle), "LoadFromFile_Internal")]
            [HarmonyPrefix]
            public static void PreLoadFromFile(ref string __0, out long __state)
            {
                TryRedirectDumpyBundle(ref __0);
                __state = 0;
                if (!LogFrameSpikes.Value) return;
                try
                {
                    __state = Stopwatch.GetTimestamp();
                    if (!string.IsNullOrEmpty(__0))
                        SpikeDiagnostics.LastBundleName = Path.GetFileName(__0);
                }
                catch { }
            }

            [HarmonyPatch(typeof(AssetBundle), "LoadFromFile_Internal")]
            [HarmonyPostfix]
            public static void PostLoadFromFile(long __state)
            {
                if (!LogFrameSpikes.Value || __state == 0) return;
                try
                {
                    double ms = (Stopwatch.GetTimestamp() - __state) * 1000.0 / Stopwatch.Frequency;
                    SpikeDiagnostics.AbSyncCount++;
                    SpikeDiagnostics.AbSyncMs += ms;
                }
                catch { }
            }

            [HarmonyPatch(typeof(AssetBundle), "LoadFromFileAsync_Internal")]
            [HarmonyPrefix]
            public static void PreLoadFromFileAsync(ref string __0)
            {
                TryRedirectDumpyBundle(ref __0);
                if (!LogFrameSpikes.Value) return;
                try
                {
                    SpikeDiagnostics.AbAsyncCount++;
                    if (!string.IsNullOrEmpty(__0))
                        SpikeDiagnostics.LastBundleName = Path.GetFileName(__0);
                }
                catch { }
            }
        }

        [HarmonyPatch]
        public static class DumpyRingoConfigPatches
        {
            private static readonly Dictionary<Game.Common.eLocation, (string offText, string onText)> _onOffCache =
                new Dictionary<Game.Common.eLocation, (string, string)>();
            private static bool _loggedCategoryAdd = false;
            private static bool _loggedDirectAppend = false;
            private static MapNew.MapCharaCtrl_PlayerBase _pendingReloadCtrl = null;
            private static MapNew.MapChara _pendingRemountChara = null;
            private static bool _pendingReloadActive = false;
            private static bool _pendingHadWeapon = false;
            private static int _pendingWeaponWaitFrames = 0;
            private static int _pendingSavedStateHash = 0;
            private static float _pendingSavedNormTime = 0f;
            private static bool _pendingUnpauseSnap = false;
            private static AnimatorCullingMode _pendingPrevCulling = AnimatorCullingMode.CullUpdateTransforms;
            private static int _pendingUnpausePostFrames = 0;
            private static int _pendingUnpauseTimeoutFrames = 0;

            private static Game.Common.eLocation GetCurrentTextLocation()
            {
                try
                {
                    return Game.Common.Localize.GetLocation(Game.Common.Localize.eCategory.Text);
                }
                catch
                {
                    return Game.Common.eLocation.En;
                }
            }

            internal static string GetLocalizedDumpyTitle()
            {
                return GetCurrentTextLocation() switch
                {
                    Game.Common.eLocation.Jp => "デッカリンゴ",
                    Game.Common.eLocation.En => "Dumpy Ringo",
                    Game.Common.eLocation.Es => "Ringo Caderona",
                    Game.Common.eLocation.Fr => "Ringo Pulpeuse",
                    Game.Common.eLocation.It => "Ringo Formosa",
                    Game.Common.eLocation.Gr => "Pralle Ringo",
                    Game.Common.eLocation.Ko => "빵빵 링고",
                    Game.Common.eLocation.Cn => "肉感林檎",
                    Game.Common.eLocation.Tw => "肉感林檎",
                    _ => "Dumpy Ringo"
                };
            }

            internal static string GetLocalizedDumpyHelp()
            {
                return GetCurrentTextLocation() switch
                {
                    Game.Common.eLocation.Jp => "リンゴの3Dモデルとモーションの変更を切り替えます。",
                    Game.Common.eLocation.En => "Toggle Ringo's custom 3D model and animations.",
                    Game.Common.eLocation.Es => "Activa o desactiva el modelo 3D y las animaciones modificadas de Ringo.",
                    Game.Common.eLocation.Fr => "Active ou désactive le modèle 3D et les animations modifiées de Ringo.",
                    Game.Common.eLocation.It => "Attiva o disattiva il modello 3D e le animazioni modificate di Ringo.",
                    Game.Common.eLocation.Gr => "Schaltet Ringos angepasstes 3D-Modell und die Animationen um.",
                    Game.Common.eLocation.Ko => "링고의 커스텀 3D 모델 및 모션 적용 여부를 전환합니다.",
                    Game.Common.eLocation.Cn => "切换林檎的自定义3D模型与动作。",
                    Game.Common.eLocation.Tw => "切換林檎的自訂3D模型與動作。",
                    _ => "Toggle Ringo's custom 3D model and animations."
                };
            }

            internal static string GetLocalizedOnOff(bool on)
            {
                var loc = GetCurrentTextLocation();
                if (!_onOffCache.TryGetValue(loc, out var pair))
                {
                    string offText = "OFF";
                    string onText = "ON";
                    try
                    {
                        var probe = new Game.UI.Camp.PcConfigData(Game.UI.Camp.CampPcConfigListView.ePcConfigType.GRAPHIC_BLOOM);
                        probe.Value = 0;
                        string pOff = probe.GetConfigText();
                        probe.Value = 1;
                        string pOn = probe.GetConfigText();
                        if (!string.IsNullOrEmpty(pOff) && !string.IsNullOrEmpty(pOn) && pOff != pOn)
                        {
                            offText = pOff;
                            onText = pOn;
                        }
                    }
                    catch { }
                    pair = (offText, onText);
                    _onOffCache[loc] = pair;
                    Log.LogInfo($"[DumpyRingo] Localized ON/OFF for {loc}: off='{offText}' on='{onText}'");
                }
                return on ? pair.onText : pair.offText;
            }

            private static bool IsDumpy(Game.UI.Camp.PcConfigData d) =>
                d != null && d.pcConfigType == DumpyRingoConfigType;

            private static void InitDumpyData(Game.UI.Camp.PcConfigData d)
            {
                if (d == null) return;
                d.pcConfigType = DumpyRingoConfigType;
                d.ControlType = Game.UI.Camp.ePcConfigCtrlType.Select;
                d.ValueMin = 0;
                d.ValueMax = 1;
                int v = DumpyRingoEnabled.Value ? 1 : 0;
                d.Value = v;
                d.ValueTmp = v;
            }

            private static Game.UI.Camp.PcConfigData FindDumpyItem(Game.UI.Camp.CampPcConfigListView view)
            {
                try
                {
                    var node = view?.configList?.GetFirst();
                    int guard = 0;
                    while (node != null && guard++ < 128)
                    {
                        if (IsDumpy(node.Value)) return node.Value;
                        node = node.Next;
                    }
                }
                catch { }
                return null;
            }

            private static void EnsureCategoryEntry(Game.UI.Camp.CampPcConfigListView view)
            {
                if (DumpyBundleMap.Count == 0 || view == null) return;
                try
                {
                    var old = view.pcConfigCategoryList;
                    if (old == null) return;
                    for (int i = 0; i < old.Length; i++)
                    {
                        if (old[i] != null && old[i].list == DumpyRingoConfigType)
                            return;
                    }

                    var next = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<Game.UI.Camp.CampPcConfigListView.PcConfigCategoryList>(old.Length + 1);
                    for (int i = 0; i < old.Length; i++)
                        next[i] = old[i];
                    next[old.Length] = new Game.UI.Camp.CampPcConfigListView.PcConfigCategoryList(
                        DumpyRingoConfigType,
                        Game.UI.Camp.CampPcConfigView.eCampPcConfigType.GAME_PLAY);
                    view.pcConfigCategoryList = next;
                }
                catch (Exception ex)
                {
                    Log.LogWarning($"[DumpyRingo] EnsureCategoryEntry failed: {ex.Message}");
                }
            }

            // --- PcConfigData patches ---
            [HarmonyPatch(typeof(Game.UI.Camp.PcConfigData), nameof(Game.UI.Camp.PcConfigData.GetConfigTitleText))]
            [HarmonyPrefix]
            public static bool PreGetConfigTitleText(Game.UI.Camp.PcConfigData __instance, ref string __result)
            {
                if (!IsDumpy(__instance)) return true;
                __result = GetLocalizedDumpyTitle();
                return false;
            }

            [HarmonyPatch(typeof(Game.UI.Camp.PcConfigData), nameof(Game.UI.Camp.PcConfigData.GetConfigText))]
            [HarmonyPrefix]
            public static bool PreGetConfigText(Game.UI.Camp.PcConfigData __instance, ref string __result)
            {
                if (!IsDumpy(__instance)) return true;
                __result = GetLocalizedOnOff(__instance.Value != 0);
                return false;
            }

            [HarmonyPatch(typeof(Game.UI.Camp.PcConfigData), nameof(Game.UI.Camp.PcConfigData.GetConfigHelpText))]
            [HarmonyPrefix]
            public static bool PreGetConfigHelpText(Game.UI.Camp.PcConfigData __instance, ref string __result)
            {
                if (!IsDumpy(__instance)) return true;
                __result = GetLocalizedDumpyHelp();
                return false;
            }

            [HarmonyPatch(typeof(Game.UI.Camp.PcConfigData), nameof(Game.UI.Camp.PcConfigData.SetConfigData))]
            [HarmonyPrefix]
            public static bool PreSetConfigData(Game.UI.Camp.PcConfigData __instance)
            {
                if (!IsDumpy(__instance)) return true;
                InitDumpyData(__instance);
                return false;
            }

            [HarmonyPatch(typeof(Game.UI.Camp.PcConfigData), nameof(Game.UI.Camp.PcConfigData.SetGamePlayConfigData))]
            [HarmonyPrefix]
            public static bool PreSetGamePlayConfigData(Game.UI.Camp.PcConfigData __instance)
            {
                if (!IsDumpy(__instance)) return true;
                InitDumpyData(__instance);
                return false;
            }

            [HarmonyPatch(typeof(Game.UI.Camp.PcConfigData), nameof(Game.UI.Camp.PcConfigData.AddValue))]
            [HarmonyPrefix]
            public static bool PreAddValue(Game.UI.Camp.PcConfigData __instance, ref bool __result)
            {
                if (!IsDumpy(__instance)) return true;
                if (__instance.Value < __instance.ValueMax) { __instance.Value += 1; __result = true; }
                else { __result = false; }
                return false;
            }

            [HarmonyPatch(typeof(Game.UI.Camp.PcConfigData), nameof(Game.UI.Camp.PcConfigData.SubValue))]
            [HarmonyPrefix]
            public static bool PreSubValue(Game.UI.Camp.PcConfigData __instance, ref bool __result)
            {
                if (!IsDumpy(__instance)) return true;
                if (__instance.Value > __instance.ValueMin) { __instance.Value -= 1; __result = true; }
                else { __result = false; }
                return false;
            }

            [HarmonyPatch(typeof(Game.UI.Camp.PcConfigData), nameof(Game.UI.Camp.PcConfigData.IsChanged))]
            [HarmonyPrefix]
            public static bool PreIsChanged(Game.UI.Camp.PcConfigData __instance, ref bool __result)
            {
                if (!IsDumpy(__instance)) return true;
                __result = (__instance.Value != __instance.ValueTmp);
                return false;
            }

            [HarmonyPatch(typeof(Game.UI.Camp.PcConfigData), nameof(Game.UI.Camp.PcConfigData.IsInitValue))]
            [HarmonyPrefix]
            public static bool PreIsInitValue(Game.UI.Camp.PcConfigData __instance, ref bool __result)
            {
                if (!IsDumpy(__instance)) return true;
                __result = (__instance.Value == DumpyRingoDefaultInt);
                return false;
            }

            [HarmonyPatch(typeof(Game.UI.Camp.PcConfigData), nameof(Game.UI.Camp.PcConfigData.Reset))]
            [HarmonyPrefix]
            public static bool PreReset(Game.UI.Camp.PcConfigData __instance)
            {
                if (!IsDumpy(__instance)) return true;
                __instance.Value = __instance.ValueTmp;
                return false;
            }

            [HarmonyPatch(typeof(Game.UI.Camp.PcConfigData), nameof(Game.UI.Camp.PcConfigData.TmpReflectChange))]
            [HarmonyPrefix]
            public static bool PreTmpReflectChange(Game.UI.Camp.PcConfigData __instance)
            {
                if (!IsDumpy(__instance)) return true;
                return false;
            }

            [HarmonyPatch(typeof(Game.UI.Camp.PcConfigData), nameof(Game.UI.Camp.PcConfigData.IsDlcNewFlag))]
            [HarmonyPrefix]
            public static bool PreIsDlcNewFlag(Game.UI.Camp.PcConfigData __instance, ref bool __result)
            {
                if (!IsDumpy(__instance)) return true;
                __result = false;
                return false;
            }

            [HarmonyPatch(typeof(Game.UI.Camp.PcConfigData), nameof(Game.UI.Camp.PcConfigData.IsCameraOptionSlider))]
            [HarmonyPrefix]
            public static bool PreIsCameraOptionSlider(Game.UI.Camp.PcConfigData __instance, ref bool __result)
            {
                if (!IsDumpy(__instance)) return true;
                __result = false;
                return false;
            }

            // --- CampPcConfigListView patches ---
            [HarmonyPatch(typeof(Game.UI.Camp.CampPcConfigListView), nameof(Game.UI.Camp.CampPcConfigListView.Initialize))]
            [HarmonyPrefix]
            public static void PreViewInitialize(Game.UI.Camp.CampPcConfigListView __instance)
            {
                EnsureCategoryEntry(__instance);
            }

            [HarmonyPatch(typeof(Game.UI.Camp.CampPcConfigListView), nameof(Game.UI.Camp.CampPcConfigListView.InitializeList))]
            [HarmonyPrefix]
            public static void PreViewInitializeList(Game.UI.Camp.CampPcConfigListView __instance)
            {
                EnsureCategoryEntry(__instance);
            }

            [HarmonyPatch(typeof(Game.UI.Camp.CampPcConfigListView), nameof(Game.UI.Camp.CampPcConfigListView.InitializeList))]
            [HarmonyPostfix]
            public static void PostViewInitializeList(Game.UI.Camp.CampPcConfigListView __instance)
            {
                if (DumpyBundleMap.Count == 0 || __instance == null ||
                    __instance.ConfigType != Game.UI.Camp.CampPcConfigView.eCampPcConfigType.GAME_PLAY ||
                    __instance.configList == null)
                    return;

                try
                {
                    var existing = FindDumpyItem(__instance);
                    if (existing != null)
                    {
                        InitDumpyData(existing);
                        if (!_loggedCategoryAdd)
                        {
                            _loggedCategoryAdd = true;
                            Log.LogInfo($"[DumpyRingo] Gameplay option added via category list (total={__instance.configList.GetCount()})");
                        }
                    }
                    else
                    {
                        var item = new Game.UI.Camp.PcConfigData(DumpyRingoConfigType);
                        InitDumpyData(item);
                        __instance.configList.AddLast(item);
                        if (!_loggedDirectAppend)
                        {
                            _loggedDirectAppend = true;
                            Log.LogInfo($"[DumpyRingo] Gameplay option appended directly to configList (total={__instance.configList.GetCount()})");
                        }
                    }
                }
                catch (Exception ex)
                {
                    Log.LogWarning($"[DumpyRingo] PostViewInitializeList failed: {ex.Message}");
                }
            }

            [HarmonyPatch(typeof(Game.UI.Camp.CampPcConfigListView), nameof(Game.UI.Camp.CampPcConfigListView.CheckChangeValue))]
            [HarmonyPrefix]
            public static bool PreCheckChangeValue(Game.UI.Camp.CampPcConfigListView.ePcConfigType __0)
            {
                if (__0 == DumpyRingoConfigType) return false;
                return true;
            }

            [HarmonyPatch(typeof(Game.UI.Camp.CampPcConfigListView), nameof(Game.UI.Camp.CampPcConfigListView.IsChanged))]
            [HarmonyPostfix]
            public static void PostViewIsChanged(Game.UI.Camp.CampPcConfigListView __instance, ref bool __result)
            {
                if (!__result && __instance != null &&
                    __instance.ConfigType == Game.UI.Camp.CampPcConfigView.eCampPcConfigType.GAME_PLAY)
                {
                    var item = FindDumpyItem(__instance);
                    if (item != null && item.Value != item.ValueTmp)
                        __result = true;
                }
            }

            [HarmonyPatch(typeof(Game.UI.Camp.CampPcConfigListView), nameof(Game.UI.Camp.CampPcConfigListView.IsInitValue))]
            [HarmonyPostfix]
            public static void PostViewIsInitValue(Game.UI.Camp.CampPcConfigListView __instance, Game.UI.Camp.CampPcConfigView.eCampPcConfigType __0, ref bool __result)
            {
                if (__result && __0 == Game.UI.Camp.CampPcConfigView.eCampPcConfigType.GAME_PLAY && DumpyBundleMap.Count > 0)
                {
                    var item = FindDumpyItem(__instance);
                    int val = item != null ? item.Value : (DumpyRingoEnabled.Value ? 1 : 0);
                    if (val != DumpyRingoDefaultInt)
                        __result = false;
                }
            }

            private static void EvictAtResource(AtLib.AtResourceManager rm, AtLib.AtResource res)
            {
                if (res == null) return;
                // MUST pass false so live/pooled Ringo materials, meshes, and animations are never destroyed.
                try { res.UnloadAssetBundle(false); } catch { }
                try
                {
                    if (rm != null && rm.m_ResourceList != null)
                        rm.m_ResourceList.Remove(res);
                }
                catch { }
            }

            internal static void EvictCachedRingoResources()
            {
                try
                {
                    var cm = CharacterManager.Instance;
                    var rm = AtLib.AtResourceManager.Instance;
                    if (cm == null || cm.m_CharaResData == null)
                    {
                        Log.LogInfo("[DumpyRingo] Evict skipped (CharacterManager unavailable).");
                        return;
                    }

                    int evicted = 0;
                    for (int c = cm.m_CharaResData.Count - 1; c >= 0; c--)
                    {
                        var crd = cm.m_CharaResData[c];
                        if (crd == null || string.IsNullOrEmpty(crd.m_CharaName) ||
                            !crd.m_CharaName.Contains("pc001", StringComparison.OrdinalIgnoreCase))
                            continue;

                        if (crd.m_ModelResData != null)
                        {
                            for (int i = crd.m_ModelResData.Count - 1; i >= 0; i--)
                            {
                                var m = crd.m_ModelResData[i];
                                string bn = m?.m_ModelBundle ?? "";
                                if (bn.Contains("dress00", StringComparison.OrdinalIgnoreCase) ||
                                    bn.Contains("dress01", StringComparison.OrdinalIgnoreCase))
                                {
                                    EvictAtResource(rm, m.m_Resource);
                                    crd.m_ModelResData.RemoveAt(i);
                                    evicted++;
                                    Log.LogInfo($"[DumpyRingo] Evicted model '{bn}'");
                                }
                            }
                        }

                        if (crd.m_MotionResData != null)
                        {
                            for (int i = crd.m_MotionResData.Count - 1; i >= 0; i--)
                            {
                                var mo = crd.m_MotionResData[i];
                                string cn = mo?.m_ControllerName ?? "";
                                if (cn.Contains("pc001_field", StringComparison.OrdinalIgnoreCase) ||
                                    cn.Contains("pc001_event", StringComparison.OrdinalIgnoreCase))
                                {
                                    EvictAtResource(rm, mo.m_Resource);
                                    crd.m_MotionResData.RemoveAt(i);
                                    evicted++;
                                    Log.LogInfo($"[DumpyRingo] Evicted motion '{cn}'");
                                }
                            }
                        }
                    }

                    // Also release any lingering pc001 AssetBundle containers (unloadAllLoadedObjects=false)
                    // so repeated ON/OFF toggles always load the newly redirected bundle cleanly.
                    try
                    {
                        var loadedBundles = AssetBundle.GetAllLoadedAssetBundles();
                        if (loadedBundles != null)
                        {
                            var enumerator = loadedBundles.GetEnumerator().Cast<Il2CppSystem.Collections.IEnumerator>();
                            while (enumerator.MoveNext())
                            {
                                var ab = enumerator.Current?.TryCast<AssetBundle>();
                                if (ab == null) continue;
                                string an = ab.name ?? "";
                                if (an.Contains("pc001_dress00_model", StringComparison.OrdinalIgnoreCase) ||
                                    an.Contains("pc001_dress01_model", StringComparison.OrdinalIgnoreCase) ||
                                    an.Contains("pc001_field", StringComparison.OrdinalIgnoreCase) ||
                                    an.Contains("pc001_event", StringComparison.OrdinalIgnoreCase))
                                {
                                    ab.Unload(false);
                                    evicted++;
                                    Log.LogInfo($"[DumpyRingo] Unloaded bundle container '{an}' (unloadAllLoadedObjects=false)");
                                }
                            }
                        }
                    }
                    catch { }

                    Log.LogInfo($"[DumpyRingo] Evicted {evicted} cached Ringo resource(s) for live reload.");
                }
                catch (Exception ex)
                {
                    Log.LogWarning($"[DumpyRingo] EvictCachedRingoResources error: {ex.Message}");
                }
            }

            internal static void TryLiveReloadRingo()
            {
                try
                {
                    var charaMgr = MapNew.MapCharaManager.Instance;
                    if (charaMgr == null)
                    {
                        Log.LogInfo("[DumpyRingo] Live reload skipped (not in map).");
                        return;
                    }

                    var playerCtrl = charaMgr.GetPlayerChara();
                    var mapChara = playerCtrl?.Chara;
                    var model = mapChara?.Model;
                    if (mapChara == null || model == null)
                    {
                        Log.LogInfo("[DumpyRingo] Live reload skipped (no active player model).");
                        return;
                    }

                    var chrId = model.m_chrId;
                    int dressId = model.m_DressID;
                    var mode = model.m_Mode;
                    int mapCharaId = mapChara.MapCharaID;
                    var parentTr = mapChara.m_ParentTr;
                    bool hadWeapon = mapChara.m_IsAutoMountWeapon;
                    try { hadWeapon = hadWeapon || mapChara.IsActiveWeapon() || MapNew.MapManager.IsActiveAreaDungeon; } catch { }
                    bool isUseCharaCtrl = mapChara.m_IsUseCharaCtrl;
                    var onLoaded = mapChara.m_OnLoaded;

                    Log.LogInfo($"[DumpyRingo] Live-reloading Ringo in-room (chrId={chrId}, dress={dressId}, mode={mode}, hadWeapon={hadWeapon}, DumpyRingoEnabled={DumpyRingoEnabled.Value})...");

                    // Snapshot exact Animator state before terminating so we restore it immediately on load.
                    _pendingSavedStateHash = 0;
                    _pendingSavedNormTime = 0f;
                    try
                    {
                        var oldAnim = model.GetAnimator();
                        if (oldAnim != null)
                        {
                            var st = oldAnim.GetCurrentAnimatorStateInfo(0);
                            _pendingSavedStateHash = st.fullPathHash;
                            _pendingSavedNormTime = st.normalizedTime % 1f;
                        }
                    }
                    catch { }

                    // Prevent old instance from being returned to CharacterPool and reused
                    model.m_IsPool = false;

                    // 1. Release current Ringo cleanly with valid m_DressID
                    mapChara.Terminate();

                    // 2. Evict cached pc001 model & motion AssetBundles so fresh bundles load from disk
                    EvictCachedRingoResources();

                    // 3. Re-initialize Ringo identically to MapChara.ChangeCharaDress
                    mapChara.Initialize(chrId, mode, dressId, mapCharaId, parentTr, hadWeapon, isUseCharaCtrl, onLoaded, null);
                    mapChara.m_State = MapNew.MapChara.eState.Loading;
                    _pendingReloadCtrl = playerCtrl;
                    _pendingRemountChara = mapChara;
                    _pendingHadWeapon = hadWeapon;
                    _pendingReloadActive = true;
                    _pendingWeaponWaitFrames = 0;
                    _pendingUnpauseSnap = false;
                    _pendingUnpausePostFrames = 0;
                    _pendingUnpauseTimeoutFrames = 0;
                }
                catch (Exception ex)
                {
                    Log.LogWarning($"[DumpyRingo] Live reload failed: {ex.Message}");
                }
            }

            internal static void TickPendingLiveReload()
            {
                if (!_pendingReloadActive && _pendingWeaponWaitFrames <= 0 && !_pendingUnpauseSnap) return;
                try
                {
                    var ch = _pendingRemountChara;
                    if (_pendingReloadActive)
                    {
                        if (ch == null || ch.Model == null || ch.State != MapNew.MapChara.eState.Loaded)
                            return;

                        _pendingReloadActive = false;

                        // Force idle animation & keep AlwaysAnimate active until the map unpauses so Ringo never flashes in T-pose.
                        try { ch.PlayAnimation(MapNew.eMapCharaAnimState.Idle, true, false, false); } catch { }
                        try { _pendingReloadCtrl?.ForceIdleAnimation(); } catch { }
                        float prevSpeed = -1f;
                        bool wasEnabled = false;
                        bool graphValid = false;
                        string prevCullingName = "?";
                        try
                        {
                            var anim = ch.Model.GetAnimator();
                            if (anim != null)
                            {
                                wasEnabled = anim.enabled;
                                prevSpeed = anim.speed;
                                _pendingPrevCulling = anim.cullingMode;
                                prevCullingName = _pendingPrevCulling.ToString();
                                if (!wasEnabled) anim.enabled = true;
                                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                                anim.speed = 1f;
                                if (_pendingSavedStateHash != 0)
                                {
                                    try { ch.Model.Play(_pendingSavedStateHash, 0, _pendingSavedNormTime); } catch { }
                                    anim.Play(_pendingSavedStateHash, 0, _pendingSavedNormTime);
                                }
                                anim.Update(0f);
                                anim.Update(0.016f);
                                anim.speed = prevSpeed;
                                if (!wasEnabled) anim.enabled = false;
                            }
                        }
                        catch { }
                        try
                        {
                            var graph = ch.Model.GetGraph();
                            graphValid = graph.IsValid();
                            if (graphValid) graph.Evaluate(0.05f);
                        }
                        catch { }

                        _pendingUnpauseSnap = true;
                        _pendingUnpausePostFrames = 0;
                        _pendingUnpauseTimeoutFrames = 1800;

                        if (_pendingHadWeapon)
                        {
                            if (!ch.IsLoadedWeapon())
                                ch.MountWeapon();
                            ch.SetActiveWeapon(true);
                            _pendingWeaponWaitFrames = 120;
                        }

                        try { MapNew.MapManager.Instance?.ResetPlayerEmissionAndToggleMesh(); } catch { }
                        Log.LogInfo($"[DumpyRingo] Pose evaluated after live reload (savedHash=0x{_pendingSavedStateHash:X}, prevSpeed={prevSpeed:F2}, wasEnabled={wasEnabled}, prevCulling={prevCullingName}, graphValid={graphValid}, hadWeapon={_pendingHadWeapon}).");
                    }
                    else if (_pendingWeaponWaitFrames > 0)
                    {
                        _pendingWeaponWaitFrames--;
                        if (ch != null && ch.IsLoadedWeapon())
                        {
                            ch.SetActiveWeapon(true);
                            Log.LogInfo("[DumpyRingo] Activated re-mounted weapon.");
                            _pendingWeaponWaitFrames = 0;
                            if (!_pendingUnpauseSnap)
                            {
                                _pendingRemountChara = null;
                                _pendingReloadCtrl = null;
                            }
                        }
                        else if (_pendingWeaponWaitFrames == 0 && !_pendingUnpauseSnap)
                        {
                            _pendingRemountChara = null;
                            _pendingReloadCtrl = null;
                        }
                    }

                    if (_pendingUnpauseSnap)
                    {
                        _pendingUnpauseTimeoutFrames--;
                        if (ch == null || ch.Model == null || _pendingUnpauseTimeoutFrames <= 0)
                        {
                            try
                            {
                                var anim = ch?.Model?.GetAnimator();
                                if (anim != null) anim.cullingMode = _pendingPrevCulling;
                            }
                            catch { }
                            _pendingUnpauseSnap = false;
                            _pendingWeaponWaitFrames = 0;
                            _pendingRemountChara = null;
                            _pendingReloadCtrl = null;
                            return;
                        }

                        bool isPaused = false;
                        try { isPaused = ch.m_IsPause; } catch { }
                        if (!isPaused)
                        {
                            if (_pendingUnpausePostFrames == 0)
                            {
                                try
                                {
                                    var anim = ch.Model.GetAnimator();
                                    if (anim != null)
                                    {
                                        if (_pendingSavedStateHash != 0)
                                        {
                                            try { ch.Model.Play(_pendingSavedStateHash, 0, _pendingSavedNormTime); } catch { }
                                            anim.Play(_pendingSavedStateHash, 0, _pendingSavedNormTime);
                                        }
                                        anim.Update(0f);
                                        anim.Update(0.016f);
                                    }
                                }
                                catch { }
                                try
                                {
                                    var graph = ch.Model.GetGraph();
                                    if (graph.IsValid()) graph.Evaluate(0.016f);
                                }
                                catch { }
                                Log.LogInfo($"[DumpyRingo] Re-snapped idle pose on Camp unpause (hash=0x{_pendingSavedStateHash:X}).");
                            }

                            _pendingUnpausePostFrames++;
                            if (_pendingUnpausePostFrames >= 3)
                            {
                                try
                                {
                                    var anim = ch.Model.GetAnimator();
                                    if (anim != null) anim.cullingMode = _pendingPrevCulling;
                                }
                                catch { }
                                _pendingUnpauseSnap = false;
                                if (_pendingWeaponWaitFrames <= 0)
                                {
                                    _pendingRemountChara = null;
                                    _pendingReloadCtrl = null;
                                }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    _pendingReloadActive = false;
                    _pendingUnpauseSnap = false;
                    _pendingWeaponWaitFrames = 0;
                    _pendingRemountChara = null;
                    _pendingReloadCtrl = null;
                    Log.LogWarning($"[DumpyRingo] Pending live reload error: {ex.Message}");
                }
            }

            [HarmonyPatch(typeof(Game.UI.Camp.CampPcConfigListView), nameof(Game.UI.Camp.CampPcConfigListView.SaveConfig))]
            [HarmonyPrefix]
            public static void PreSaveConfig(Game.UI.Camp.CampPcConfigListView __instance)
            {
                if (__instance == null ||
                    __instance.ConfigType != Game.UI.Camp.CampPcConfigView.eCampPcConfigType.GAME_PLAY)
                    return;

                var item = FindDumpyItem(__instance);
                if (item != null)
                {
                    bool next = (item.Value != 0);
                    bool changed = (DumpyRingoEnabled.Value != next);
                    DumpyRingoEnabled.Value = next;
                    item.ValueTmp = item.Value;
                    if (changed)
                    {
                        Log.LogInfo($"[DumpyRingo] Applied DumpyRingoEnabled={next} — triggering live reload.");
                        TryLiveReloadRingo();
                    }
                }
            }

            [HarmonyPatch(typeof(Game.UI.Camp.CampPcConfigListView), nameof(Game.UI.Camp.CampPcConfigListView.ResetConfig))]
            [HarmonyPrefix]
            public static void PreResetConfig(Game.UI.Camp.CampPcConfigListView __instance)
            {
                if (__instance == null ||
                    __instance.ConfigType != Game.UI.Camp.CampPcConfigView.eCampPcConfigType.GAME_PLAY)
                    return;

                bool changed = (DumpyRingoEnabled.Value != DumpyRingoDefaultBool);
                DumpyRingoEnabled.Value = DumpyRingoDefaultBool;
                var item = FindDumpyItem(__instance);
                if (item != null)
                {
                    item.Value = DumpyRingoDefaultInt;
                    item.ValueTmp = DumpyRingoDefaultInt;
                }
                if (changed)
                {
                    Log.LogInfo($"[DumpyRingo] Reset to default DumpyRingoEnabled={DumpyRingoDefaultBool} — triggering live reload.");
                    TryLiveReloadRingo();
                }
            }

            [HarmonyPatch(typeof(Game.UI.Camp.CampPcConfigListView), nameof(Game.UI.Camp.CampPcConfigListView.RestoreConfig))]
            [HarmonyPostfix]
            public static void PostRestoreConfig(Game.UI.Camp.CampPcConfigListView __instance)
            {
                if (__instance == null ||
                    __instance.ConfigType != Game.UI.Camp.CampPcConfigView.eCampPcConfigType.GAME_PLAY)
                    return;

                var item = FindDumpyItem(__instance);
                if (item != null)
                    InitDumpyData(item);
            }

            // --- CampPcConfigListCell rendering guard ---
            [HarmonyPatch(typeof(Game.UI.Camp.CampPcConfigListCell), nameof(Game.UI.Camp.CampPcConfigListCell.UpdateView))]
            [HarmonyPostfix]
            public static void PostCellUpdateView(Game.UI.Camp.CampPcConfigListCell __instance, Game.UI.Camp.PcConfigData __0, bool __1)
            {
                if (__instance == null || !IsDumpy(__0)) return;
                try
                {
                    string title = GetLocalizedDumpyTitle();
                    if (__instance.m_Title != null && __instance.m_Title.GetText() != title)
                    {
                        __instance.m_Title.SetText(title);
                        __instance.m_Title.DirtyForce();
                    }

                    string valText = GetLocalizedOnOff(__0.Value != 0);
                    if (__instance.m_Text != null && __instance.m_Text.GetText() != valText)
                    {
                        __instance.m_Text.SetText(valText);
                        __instance.m_Text.DirtyForce();
                    }

                    if (__instance.m_volumeRoot != null && __instance.m_volumeRoot.activeSelf)
                        __instance.m_volumeRoot.SetActive(false);

                    bool canLeft = __0.Value > __0.ValueMin;
                    bool canRight = __0.Value < __0.ValueMax;

                    if (__instance.m_left_on != null && __instance.m_left_on.gameObject != null)
                        __instance.m_left_on.gameObject.SetActive(canLeft && __1);
                    if (__instance.m_left_off != null && __instance.m_left_off.gameObject != null)
                        __instance.m_left_off.gameObject.SetActive(canLeft && !__1);
                    if (__instance.m_right_on != null && __instance.m_right_on.gameObject != null)
                        __instance.m_right_on.gameObject.SetActive(canRight && __1);
                    if (__instance.m_right_off != null && __instance.m_right_off.gameObject != null)
                        __instance.m_right_off.gameObject.SetActive(canRight && !__1);
                }
                catch { }
            }
        }

        [HarmonyPatch]
        public static class DisplayPatches
        {
            private static string _lastDisplayLog = "";
            private static readonly HashSet<string> _loggedModeCalls = new HashSet<string>();

            private static Game.Common.eGameGraphicsScreenModeSetting GetTargetGameScreenMode() =>
                WindowMode.Value switch
                {
                    1 => Game.Common.eGameGraphicsScreenModeSetting.FullScreen,
                    2 => Game.Common.eGameGraphicsScreenModeSetting.Window,
                    _ => Game.Common.eGameGraphicsScreenModeSetting.ExclusiveFullScreen
                };

            private static FullScreenMode GetTargetUnityFullScreenMode() =>
                WindowMode.Value switch
                {
                    1 => FullScreenMode.FullScreenWindow,
                    2 => FullScreenMode.Windowed,
                    _ => FullScreenMode.ExclusiveFullScreen
                };

            [HarmonyPatch(typeof(Game.Common.ConfigCtrl), nameof(Game.Common.ConfigCtrl.SetDisplayAndResolutionAll))]
            [HarmonyPrefix]
            public static bool PreSetDisplayAndResolutionAll(
                ref bool __0, ref bool __1, bool __2, int __3,
                ref Game.Common.eGameGraphicsScreenModeSetting __4,
                ref int __5, ref int __6)
            {
                if (!EnableCustomResolution.Value) return true;
                try
                {
                    int targetW = ResolutionWidth.Value;
                    int targetH = ResolutionHeight.Value;
                    var mode = GetTargetGameScreenMode();

                    int curW = Screen.width;
                    int curH = Screen.height;
                    var curMode = Screen.fullScreenMode;
                    bool curIsFs = Screen.fullScreen;

                    string diag = $"in(reso={__0},screen={__1},mode={__4},{__5}x{__6}) cur({curW}x{curH},{curMode},fs={curIsFs}) -> target({targetW}x{targetH},{mode})";
                    if (diag != _lastDisplayLog)
                    {
                        _lastDisplayLog = diag;
                        Log.LogInfo($"[Display] {diag}");
                    }

                    // If already fullscreen at the desired resolution (e.g. SteamOS Gamescope 1280x800),
                    // skip redundant SetResolution/mode switches that cause Wine/Gamescope black-screen focus loss on boot.
                    bool wantFs = (mode != Game.Common.eGameGraphicsScreenModeSetting.Window);
                    if (curW == targetW && curH == targetH && (wantFs ? curIsFs : !curIsFs))
                    {
                        Log.LogInfo("[Display] Already at target resolution & fullscreen state — skipping redundant mode switch.");
                        return false;
                    }

                    __0 = true;
                    __1 = true;
                    __4 = mode;
                    __5 = targetW;
                    __6 = targetH;
                }
                catch (Exception ex)
                {
                    Log.LogWarning($"[Display] SetDisplayAndResolutionAll patch error: {ex.Message}");
                }
                return true;
            }

            [HarmonyPatch(typeof(Game.Common.ConfigCtrl), nameof(Game.Common.ConfigCtrl.setScreenMode))]
            [HarmonyPrefix]
            public static bool PreSetScreenMode(ref int __0, ref int __1, ref Game.Common.eGameGraphicsScreenModeSetting __2)
            {
                if (!EnableCustomResolution.Value) return true;
                try
                {
                    int targetW = ResolutionWidth.Value;
                    int targetH = ResolutionHeight.Value;
                    var targetGameMode = GetTargetGameScreenMode();
                    var targetUnityMode = GetTargetUnityFullScreenMode();

                    string key = $"setScreenMode({__0}x{__1},{__2})->{targetW}x{targetH},{targetGameMode}";
                    if (_loggedModeCalls.Add(key))
                        Log.LogInfo($"[Display] {key}");

                    __0 = targetW;
                    __1 = targetH;
                    __2 = targetGameMode;

                    if (Screen.width == targetW && Screen.height == targetH && Screen.fullScreenMode == targetUnityMode)
                        return false;
                }
                catch { }
                return true;
            }

            [HarmonyPatch(typeof(Screen), nameof(Screen.SetResolution), new Type[] { typeof(int), typeof(int), typeof(FullScreenMode), typeof(int) })]
            [HarmonyPrefix]
            public static bool PreSetResolution4(ref int __0, ref int __1, ref FullScreenMode __2, int __3)
            {
                if (!EnableCustomResolution.Value) return true;
                try
                {
                    int targetW = ResolutionWidth.Value;
                    int targetH = ResolutionHeight.Value;
                    var targetUnityMode = GetTargetUnityFullScreenMode();

                    if (__0 != targetW || __1 != targetH || __2 != targetUnityMode)
                    {
                        string key = $"SetResolution4({__0}x{__1},{__2},{__3})->{targetW}x{targetH},{targetUnityMode}";
                        if (_loggedModeCalls.Add(key))
                            Log.LogInfo($"[Display] {key}");
                    }

                    __0 = targetW;
                    __1 = targetH;
                    __2 = targetUnityMode;

                    if (Screen.width == targetW && Screen.height == targetH && Screen.fullScreenMode == targetUnityMode)
                        return false;
                }
                catch { }
                return true;
            }

            [HarmonyPatch(typeof(Screen), nameof(Screen.SetResolution), new Type[] { typeof(int), typeof(int), typeof(FullScreenMode) })]
            [HarmonyPrefix]
            public static bool PreSetResolution3(ref int __0, ref int __1, ref FullScreenMode __2)
            {
                if (!EnableCustomResolution.Value) return true;
                try
                {
                    int targetW = ResolutionWidth.Value;
                    int targetH = ResolutionHeight.Value;
                    var targetUnityMode = GetTargetUnityFullScreenMode();

                    if (__0 != targetW || __1 != targetH || __2 != targetUnityMode)
                    {
                        string key = $"SetResolution3({__0}x{__1},{__2})->{targetW}x{targetH},{targetUnityMode}";
                        if (_loggedModeCalls.Add(key))
                            Log.LogInfo($"[Display] {key}");
                    }

                    __0 = targetW;
                    __1 = targetH;
                    __2 = targetUnityMode;

                    if (Screen.width == targetW && Screen.height == targetH && Screen.fullScreenMode == targetUnityMode)
                        return false;
                }
                catch { }
                return true;
            }
        }

        [HarmonyPatch]
        public static class ParticlePatches
        {
            [HarmonyPatch(typeof(ParticleSystem), nameof(ParticleSystem.Play), new Type[0])]
            [HarmonyPrefix]
            public static void OnParticlePlay(ParticleSystem __instance)
            {
                if (LogFrameSpikes.Value)
                {
                    SpikeDiagnostics.ParticlePlays++;
                }
                if (!SteamDeckPresetActive.Value || !EnableParticleCap.Value || __instance == null) return;
                try
                {
                    if (__instance.maxParticles > MaxParticlesCap.Value)
                    {
                        __instance.maxParticles = MaxParticlesCap.Value;
                    }
                }
                catch { }
            }
        }

        [HarmonyPatch]
        public static class FrameTickPatches
        {
            private static int _lastPreFrame = -1;
            private static int _lastFrame = -1;
            private static float _smoothedDt = 1f / 60f;
            private static float _drsTimer = 0f;
            private static float _telemetryTimer = 0f;
            private static int _stableHighFrames = 0;
            private static readonly HashSet<string> _loggedCameras = new HashSet<string>();
            private static readonly HashSet<string> _loggedCanvases = new HashSet<string>();
            private static string _lastCanvasScene = "";
            private static float _canvasScanTimer = 0f;
            private static string _movementFixScene = "";
            private static bool _dilateLogged = false;
            private static readonly Dictionary<int, (Canvas canvas, RenderMode origMode, Camera origCam, int origOrder)> _untiedCanvases = new Dictionary<int, (Canvas, RenderMode, Camera, int)>();
            private static readonly Dictionary<int, (Material mat, float origDilate)> _dilatedMats = new Dictionary<int, (Material, float)>();
            private static readonly HashSet<string> _loggedUntied = new HashSet<string>();

            internal static void SyncSdfTextDilate(bool enable)
            {
                try
                {
                    if (!enable || !SteamDeckPresetActive.Value || !UntieUIFromRenderScale.Value || Math.Abs(TextFaceDilate.Value) <= 0.001f)
                    {
                        if (_dilatedMats.Count > 0)
                        {
                            foreach (var kv in _dilatedMats)
                            {
                                try
                                {
                                    if (kv.Value.mat != null)
                                        kv.Value.mat.SetFloat("_FaceDilate", kv.Value.origDilate);
                                }
                                catch { }
                            }
                            _dilatedMats.Clear();
                            _dilateLogged = false;
                            Log.LogInfo("[UI] Restored vanilla TextMeshPro _FaceDilate.");
                        }
                        return;
                    }

                    var objs = Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<Material>());
                    if (objs == null) return;
                    int applied = 0;
                    for (int i = 0; i < objs.Length; i++)
                    {
                        var m = objs[i]?.TryCast<Material>();
                        if (m == null || m.shader == null) continue;
                        string sn = m.shader.name ?? "";
                        if (!sn.Contains("TextMeshPro") || !m.HasProperty("_FaceDilate")) continue;
                        int id = m.GetInstanceID();
                        if (!_dilatedMats.TryGetValue(id, out var entry))
                        {
                            float orig = m.GetFloat("_FaceDilate");
                            entry = (m, orig);
                            _dilatedMats[id] = entry;
                        }
                        float target = entry.origDilate + TextFaceDilate.Value;
                        if (Math.Abs(m.GetFloat("_FaceDilate") - target) > 0.001f)
                        {
                            m.SetFloat("_FaceDilate", target);
                            applied++;
                        }
                    }
                    if (!_dilateLogged && (_dilatedMats.Count > 0 || applied > 0))
                    {
                        _dilateLogged = true;
                        Log.LogInfo($"[UI] Applied SDF _FaceDilate +{TextFaceDilate.Value:F2} to {_dilatedMats.Count} TextMeshPro material(s).");
                    }
                }
                catch { }
            }

            private static readonly HashSet<string> _safeUntieAllowlist = new HashSet<string>(StringComparer.Ordinal)
            {
                "UITitle",
                "CanvasSystem",
                "Canvas",
                "ButtonHelp",
                "UIAreaInfoWindow",
                "UICommonMessageWindow",
                "UITipsWindow",
                "SubtitleObject",
                "UILoading",
                "UISaving",
                "PartyPanelManager",
                "BustupCanvas",
                "BustupCanvasBg"
            };

            private static bool ShouldUntieCanvas(Canvas c, bool inBattle)
            {
                if (c == null || !c.isActiveAndEnabled || !c.isRootCanvas) return false;
                if (c.renderMode != RenderMode.ScreenSpaceCamera || c.worldCamera == null) return false;
                string camName = c.worldCamera.name ?? "";
                if (camName != "CameraOverlay" && camName != "CameraSystem") return false;
                string n = (c.name ?? "").Replace("(Clone)", "").Trim();
                if (n == "UICanvas") return !inBattle;
                return _safeUntieAllowlist.Contains(n);
            }

            internal static void SyncUntiedCanvases(bool enable)
            {
                try
                {
                    if (!enable || !SteamDeckPresetActive.Value || !UntieUIFromRenderScale.Value)
                    {
                        if (_untiedCanvases.Count > 0)
                        {
                            foreach (var kv in _untiedCanvases)
                            {
                                try
                                {
                                    var entry = kv.Value;
                                    if (entry.canvas != null)
                                    {
                                        entry.canvas.renderMode = entry.origMode;
                                        entry.canvas.worldCamera = entry.origCam;
                                        entry.canvas.sortingOrder = entry.origOrder;
                                    }
                                }
                                catch { }
                            }
                            _untiedCanvases.Clear();
                            Log.LogInfo("[UI] Restored all untied canvases to ScreenSpaceCamera.");
                        }
                        return;
                    }

                    var canvases = UnityEngine.Object.FindObjectsOfType<Canvas>();
                    if (canvases == null) return;

                    bool inBattle = false;
                    for (int i = 0; i < canvases.Length; i++)
                    {
                        var bc = canvases[i];
                        if (bc != null && bc.isActiveAndEnabled)
                        {
                            string bn = bc.name ?? "";
                            if (bn.StartsWith("BattleTargetPanel") || bn.StartsWith("BattleSabbathStackWindow"))
                            {
                                inBattle = true;
                                break;
                            }
                        }
                    }

                    if (inBattle && _untiedCanvases.Count > 0)
                    {
                        var toRestore = new List<int>();
                        foreach (var kv in _untiedCanvases)
                        {
                            if (kv.Value.canvas != null && kv.Value.canvas.name == "UICanvas")
                            {
                                kv.Value.canvas.renderMode = kv.Value.origMode;
                                kv.Value.canvas.worldCamera = kv.Value.origCam;
                                kv.Value.canvas.sortingOrder = kv.Value.origOrder;
                                toRestore.Add(kv.Key);
                            }
                        }
                        for (int r = 0; r < toRestore.Count; r++) _untiedCanvases.Remove(toRestore[r]);
                    }

                    for (int i = 0; i < canvases.Length; i++)
                    {
                        var c = canvases[i];
                        if (!ShouldUntieCanvas(c, inBattle)) continue;
                        int id = c.GetInstanceID();
                        if (!_untiedCanvases.TryGetValue(id, out var orig))
                        {
                            orig = (c, c.renderMode, c.worldCamera, c.sortingOrder);
                            _untiedCanvases[id] = orig;
                        }
                        int orderOffset = orig.origCam != null && orig.origCam.name == "CameraSystem" ? 100 : 0;
                        c.renderMode = RenderMode.ScreenSpaceOverlay;
                        c.sortingOrder = orig.origOrder + orderOffset;
                        if (_loggedUntied.Add(c.name))
                        {
                            Log.LogInfo($"[UI] Untied canvas '{c.name}' -> ScreenSpaceOverlay (native 100%, order={c.sortingOrder})");
                        }
                    }
                }
                catch { }
            }
            private static Camera _msaaMainCam = null;
            private static bool _msaaMainCamLogged = false;
            private static UniversalAdditionalCameraData _smaaMainUacd = null;
            private static bool _smaaVanillaCaptured = false;
            private static bool _vanillaRenderPP = false;
            private static AntialiasingMode _vanillaAAMode = AntialiasingMode.None;
            private static AntialiasingQuality _vanillaAAQuality = AntialiasingQuality.Low;
            private static bool _smaaAppliedLogged = false;

            private static AntialiasingQuality ParseSmaaQuality()
            {
                string q = URPSMAAQuality.Value ?? "High";
                if (string.Equals(q, "Low", StringComparison.OrdinalIgnoreCase))
                    return AntialiasingQuality.Low;
                if (string.Equals(q, "Medium", StringComparison.OrdinalIgnoreCase))
                    return AntialiasingQuality.Medium;
                return AntialiasingQuality.High;
            }

            internal static void RestoreMainCameraAA()
            {
                try
                {
                    if (_smaaMainUacd != null && _smaaVanillaCaptured)
                    {
                        _smaaMainUacd.renderPostProcessing = _vanillaRenderPP;
                        _smaaMainUacd.antialiasing = _vanillaAAMode;
                        _smaaMainUacd.antialiasingQuality = _vanillaAAQuality;
                        _smaaAppliedLogged = false;
                        Log.LogInfo("[SMAA] Restored vanilla MainCamera AA settings.");
                    }
                }
                catch { }
                RestoreMainCameraMsaa();
            }

            internal static void RestoreMainCameraMsaa()
            {
                try
                {
                    if (_msaaMainCam != null)
                    {
                        _msaaMainCam.allowMSAA = false;
                        _msaaMainCamLogged = false;
                        Log.LogInfo("[MSAA] Restored MainCamera allowMSAA=False.");
                    }
                }
                catch { }
            }

            private static string FormatLayers(int mask)
            {
                var names = new List<string>();
                int count = 0;
                for (int i = 0; i < 32; i++)
                {
                    if ((mask & (1 << i)) != 0)
                    {
                        count++;
                        if (names.Count < 6)
                        {
                            string n = LayerMask.LayerToName(i);
                            names.Add(string.IsNullOrEmpty(n) ? $"L{i}" : n);
                        }
                    }
                }
                if (count > 6) names.Add("...");
                return names.Count > 0 ? string.Join(",", names) : "none";
            }

            [HarmonyPatch(typeof(UniversalRenderPipeline), "RenderCameraStack")]
            [HarmonyPrefix]
            public static void PreRenderCameraStack(Camera __1)
            {
                if (__1 != null)
                {
                    string cname = __1.name ?? "?";
                    if (_loggedCameras.Add(cname))
                    {
                        int stackCount = 0;
                        string renderType = "?";
                        string stackNames = "";
                        try
                        {
                            var uacd = __1.GetComponent<UniversalAdditionalCameraData>();
                            if (uacd != null)
                            {
                                renderType = uacd.renderType.ToString();
                                if (uacd.cameraStack != null)
                                {
                                    stackCount = uacd.cameraStack.Count;
                                    if (stackCount > 0)
                                    {
                                        var sn = new List<string>();
                                        for (int i = 0; i < stackCount; i++)
                                        {
                                            var oc = uacd.cameraStack[i];
                                            sn.Add(oc != null ? oc.name : "null");
                                        }
                                        stackNames = " stack=[" + string.Join(",", sn) + "]";
                                    }
                                }
                            }
                        }
                        catch { }
                        Log.LogInfo($"[Camera] name={cname} allowMSAA={__1.allowMSAA} depth={__1.depth} cullingMask=0x{__1.cullingMask:X} ({FormatLayers(__1.cullingMask)}) renderType={renderType} px={__1.pixelWidth}x{__1.pixelHeight} hasRT={__1.targetTexture != null} stackCount={stackCount}{stackNames} clearFlags={__1.clearFlags}");
                    }

                    if (cname == "MainCamera")
                    {
                        try
                        {
                            var uacd = __1.GetComponent<UniversalAdditionalCameraData>();
                            if (uacd != null)
                            {
                                if (!_smaaVanillaCaptured)
                                {
                                    _vanillaRenderPP = uacd.renderPostProcessing;
                                    _vanillaAAMode = uacd.antialiasing;
                                    _vanillaAAQuality = uacd.antialiasingQuality;
                                    _smaaVanillaCaptured = true;
                                    Log.LogInfo($"[SMAA] Captured vanilla MainCamera: renderPP={_vanillaRenderPP} aa={_vanillaAAMode} qual={_vanillaAAQuality}");
                                }

                                if (SteamDeckPresetActive.Value && EnableURPSMAA.Value)
                                {
                                    _smaaMainUacd = uacd;
                                    var q = ParseSmaaQuality();
                                    if (!uacd.renderPostProcessing ||
                                        uacd.antialiasing != AntialiasingMode.SubpixelMorphologicalAntiAliasing ||
                                        uacd.antialiasingQuality != q)
                                    {
                                        uacd.renderPostProcessing = true;
                                        uacd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                                        uacd.antialiasingQuality = q;
                                        if (!_smaaAppliedLogged)
                                        {
                                            _smaaAppliedLogged = true;
                                            Log.LogInfo($"[SMAA] Enabled native URP SMAA ({q}) on MainCamera (renderPostProcessing=True).");
                                        }
                                    }
                                }
                                else if (_smaaMainUacd == uacd && _smaaVanillaCaptured)
                                {
                                    if (uacd.renderPostProcessing != _vanillaRenderPP ||
                                        uacd.antialiasing != _vanillaAAMode ||
                                        uacd.antialiasingQuality != _vanillaAAQuality)
                                    {
                                        uacd.renderPostProcessing = _vanillaRenderPP;
                                        uacd.antialiasing = _vanillaAAMode;
                                        uacd.antialiasingQuality = _vanillaAAQuality;
                                        _smaaAppliedLogged = false;
                                    }
                                }
                            }
                        }
                        catch { }

                        try
                        {
                            if (SteamDeckPresetActive.Value && MSAASampleCount.Value > 1)
                            {
                                if (!__1.allowMSAA)
                                {
                                    __1.allowMSAA = true;
                                    _msaaMainCam = __1;
                                    if (!_msaaMainCamLogged)
                                    {
                                        _msaaMainCamLogged = true;
                                        Log.LogInfo($"[MSAA] Enabled static {MSAASampleCount.Value}x MSAA on MainCamera (allowMSAA=True).");
                                    }
                                }
                            }
                            else if (_msaaMainCam == __1 && __1.allowMSAA)
                            {
                                __1.allowMSAA = false;
                                _msaaMainCamLogged = false;
                                Log.LogInfo("[MSAA] Restored MainCamera allowMSAA=False.");
                            }
                        }
                        catch { }
                    }
                }

                int frame = Time.frameCount;
                if (frame == _lastPreFrame) return;
                _lastPreFrame = frame;
                if (SteamDeckPresetActive.Value)
                {
                    EnforceDisabledEffects(quiet: true);
                }
            }

            [HarmonyPatch(typeof(UniversalRenderPipeline), "RenderCameraStack")]
            [HarmonyPostfix]
            public static void OnRenderCameraStack(Camera __1)
            {

                int frame = Time.frameCount;
                if (frame == _lastFrame) return;
                _lastFrame = frame;

                RenderScalePatches.SyncLiveQualityLabel();
                DumpyRingoConfigPatches.TickPendingLiveReload();

                float dt = Time.unscaledDeltaTime;
                bool drsChangedThisFrame = false;

                if (dt > 0f && dt <= 0.25f)
                {
                    _smoothedDt = _smoothedDt * 0.9f + dt * 0.1f;
                    float fps = 1f / _smoothedDt;

                    if (SteamDeckPresetActive.Value && EnableAutoDRS.Value)
                    {
                        _drsTimer += dt;
                        if (_drsTimer >= DRSAdjustInterval.Value)
                        {
                            _drsTimer = 0f;
                            var urp = UniversalRenderPipeline.asset ?? GetUrpAsset();
                            if (urp != null)
                            {
                                float cur = urp.m_RenderScale;
                                float next = cur;
                                if (fps < DRSDownFpsThreshold.Value)
                                {
                                    _stableHighFrames = 0;
                                    next = Math.Max(MinRenderScale.Value, cur - DRSStepDown.Value);
                                }
                                else if (fps >= TargetFPS.Value - 0.5f)
                                {
                                    _stableHighFrames++;
                                    int requiredStableTicks = Math.Max(1, (int)Math.Ceiling(DRSUpStableSeconds.Value / Math.Max(0.1f, DRSAdjustInterval.Value)));
                                    if (_stableHighFrames >= requiredStableTicks)
                                    {
                                        _stableHighFrames = 0;
                                        next = Math.Min(MaxRenderScale.Value, cur + DRSStepUp.Value);
                                    }
                                }
                                else
                                {
                                    _stableHighFrames = 0;
                                }

                                if (Math.Abs(next - cur) >= 0.01f)
                                {
                                    urp.m_RenderScale = next;
                                    drsChangedThisFrame = true;
                                    Log.LogInfo($"[DRS] renderScale {cur:F2} -> {next:F2} (fps={fps:F1})");
                                }
                            }
                        }
                    }

                    if (LogPerfTelemetry.Value)
                    {
                        _telemetryTimer += dt;
                        if (_telemetryTimer >= TelemetryInterval.Value)
                        {
                            _telemetryTimer = 0f;
                            var urp = UniversalRenderPipeline.asset ?? GetUrpAsset();
                            float rs = urp != null ? urp.m_RenderScale : -1f;
                            var mgr = RpGraphics.RpGraphicsManager.GetImageEffectManager();
                            string passes = GetActivePasses(mgr);
                            string presetLabel = SteamDeckPresetActive.Value ? "SteamDeck" : "Vanilla";
                            Log.LogInfo($"[Telemetry] preset={presetLabel} fps={fps:F1} renderScale={rs:F2} activePasses=[{passes}]");
                        }
                    }
                }

                if (LogPerfTelemetry.Value && dt > 0f && dt <= 0.25f)
                {
                    try
                    {
                        string sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
                        if (sceneName != _lastCanvasScene)
                        {
                            _lastCanvasScene = sceneName;
                            _canvasScanTimer = 2.0f;
                            if (SteamDeckPresetActive.Value && UntieUIFromRenderScale.Value)
                            {
                                SyncUntiedCanvases(true);
                                SyncSdfTextDilate(true);
                            }
                        }
                        if (EnableMovementFix.Value && _movementFixScene != sceneName)
                        {
                            try
                            {
                                var gs = MapNew.MapManager.GlobalSettings;
                                if (gs != null && gs.m_Common != null)
                                {
                                    int fps = Math.Max(60, Screen.currentResolution.refreshRate > 0 ? Screen.currentResolution.refreshRate : 60);
                                    float blend = MovementBlendTime.Value > 0f ? MovementBlendTime.Value : (6.0f / fps);
                                    gs.m_Common.m_PlayerMoveMotionBlendTime = blend;
                                    _movementFixScene = sceneName;
                                    Log.LogInfo($"[MovementFix] refresh={fps}Hz -> PlayerMoveMotionBlendTime={blend:F3} (scene={sceneName})");
                                }
                            }
                            catch { }
                        }
                        else if (_canvasScanTimer > 0f)
                        {
                            _canvasScanTimer -= dt;
                            if (_canvasScanTimer <= 0f)
                            {
                                var canvases = UnityEngine.Object.FindObjectsOfType<Canvas>();
                                if (canvases != null)
                                {
                                    foreach (var c in canvases)
                                    {
                                        if (c != null && c.isActiveAndEnabled && c.isRootCanvas)
                                        {
                                            string key = sceneName + "|" + c.name;
                                            if (_loggedCanvases.Add(key))
                                            {
                                                string camName = c.worldCamera != null ? c.worldCamera.name : "none";
                                                Log.LogInfo($"[Canvas] scene={sceneName} name={c.name} mode={c.renderMode} cam={camName} scale={c.scaleFactor:F2} order={c.sortingOrder} layer={LayerMask.LayerToName(c.gameObject.layer)}");
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                    catch { }
                }

                if (LogFrameSpikes.Value && frame > 120 && dt * 1000f >= FrameSpikeThresholdMs.Value && dt < 5.0f)
                {
                    var urp = UniversalRenderPipeline.asset ?? GetUrpAsset();
                    float rs = urp != null ? urp.m_RenderScale : -1f;
                    var mgr = RpGraphics.RpGraphicsManager.GetImageEffectManager();
                    string passes = GetActivePasses(mgr);
                    string presetLabel = SteamDeckPresetActive.Value ? "SteamDeck" : "Vanilla";
                    string sceneName = "?";
                    try { sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name; } catch { }
                    Log.LogInfo($"[Spike] dt={dt * 1000f:F1}ms preset={presetLabel} renderScale={rs:F2} drsChanged={drsChangedThisFrame} scene={sceneName} activePasses=[{passes}] {SpikeDiagnostics.BuildAndResetSummary()}");
                }
                else
                {
                    SpikeDiagnostics.ResetIfNoSpike();
                }
            }
        }
    }
}
