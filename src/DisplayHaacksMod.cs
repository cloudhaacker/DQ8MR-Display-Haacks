using System;
using MelonLoader;
using UnityEngine;

// The DLL keeps one name (DisplayHaacks.dll) so an update simply replaces it; the version lives here instead, shown
// in MelonLoader's log and in Windows' file Properties > Details.
[assembly: System.Reflection.AssemblyVersion(DisplayHaacks.DisplayHaacksMod.Version)]
[assembly: System.Reflection.AssemblyFileVersion(DisplayHaacks.DisplayHaacksMod.Version)]
[assembly: System.Reflection.AssemblyInformationalVersion(DisplayHaacks.DisplayHaacksMod.Version)]
[assembly: System.Reflection.AssemblyTitle("Display Haacks")]
[assembly: System.Reflection.AssemblyProduct("Display Haacks")]
[assembly: System.Reflection.AssemblyCopyright("cloudhaacker (ideas, design, testing) and Claude (code), MIT")]
[assembly: MelonInfo(typeof(DisplayHaacks.DisplayHaacksMod), "Display Haacks", DisplayHaacks.DisplayHaacksMod.Version, "cloudhaacker (ideas, design, testing) and Claude (code); Unity Launcher values from TimsRetroSessions")]

namespace DisplayHaacks
{
    // Display Haacks: the Unity Launcher's choices (display mode, resolution, monitor) as rows in Dragon Quest VIII:
    // Masterpiece Reborn's own Settings > Video page, plus a row that hides or shows the Unity Launcher itself.
    public class DisplayHaacksMod : MelonMod
    {
        public const string Version = "1.0.0";
        private bool ready;

        // Late initialize runs once Unity and the game's own code are ready (Mod Haacks and the Save Manager start here too).
        public override void OnLateInitializeMelon()
        {
            MelonLogger.Msg("Display Haacks " + Version + ", platform " + Application.platform + ", OS " + SystemInfo.operatingSystem + ", game folder " + MelonUtils.GameDirectory);
            try
            {
                VideoRows.Install(HarmonyInstance, MelonUtils.GameDirectory, !Platform.UnderWine());
                ready = true;
            }
            catch (Exception e)
            {
                Exception inner = e.InnerException ?? e;
                MelonLogger.Warning("Video rows unavailable: " + inner.GetType().Name + ": " + inner.Message);
            }
        }

        public override void OnUpdate()
        {
            if (!ready) return;
            try
            {
                VideoRows.Tick();
            }
            catch (Exception e)
            {
                ready = false;
                MelonLogger.Warning("Display Haacks stopped after an error: " + e);
            }
        }

        public override void OnApplicationQuit()
        {
            if (ready) VideoRows.OnQuit();
        }
    }
}
