using BaseLib.Config;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Modding;

namespace FoolMelodyReplacer.FoolMelodyReplacerCode;

//You're recommended but not required to keep all your code in this package and all your assets in the FoolMelodyReplacer folder.
[ModInitializer(nameof(Initialize))]
public partial class MainFile : Node
{
    public const string
        ModId = "FoolMelodyReplacer"; //At the moment, this is used only for the Logger and harmony names.

    public static MegaCrit.Sts2.Core.Logging.Logger Logger { get; } =
        new(ModId, MegaCrit.Sts2.Core.Logging.LogType.Generic);

    public static void Initialize()
    {
        Godot.Bridge.ScriptManagerBridge.LookupScriptsInAssembly(System.Reflection.Assembly.GetExecutingAssembly());
        Display.MelodyCatalog.Load();
        var config = new Config.MelodyDisplayConfig();
        ModConfigRegistry.Register(ModId, config);
        config.ConfigChanged += (_, _) => Display.DisplayRefresh.Request();
        config.OnConfigReloaded += Display.DisplayRefresh.Request;
        Patch.MelodyPatches.Install(new Harmony(ModId));
    }
}
