using System.Reflection;
using Godot;
using Godot.Bridge;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Modding;
using SuperAxebot.SuperAxebotCode.Moves;
using SuperAxebot.SuperAxebotCode.Config;

namespace SuperAxebot.SuperAxebotCode;

[ModInitializer(nameof(Initialize))]
public partial class MainFile : Node
{
    public const string ModId = "SuperAxebot"; //Used for resource filepath
    public const string ResPath = $"res://{ModId}";

    public static MegaCrit.Sts2.Core.Logging.Logger Logger { get; } = new(ModId, MegaCrit.Sts2.Core.Logging.LogType.Generic);

    public static void Initialize()
    {
        // Tell the engine about this mod's own node classes (the workshop screen); only the game's are known
        // to it otherwise.
        ScriptManagerBridge.LookupScriptsInAssembly(Assembly.GetExecutingAssembly());

        Harmony harmony = new(ModId);

        harmony.PatchAll();

        SuperAxebotToggle.Register();
        CombatManager.Instance.CombatBegan += AxebotMoveCmd.OnCombatBegan;
    }
}
