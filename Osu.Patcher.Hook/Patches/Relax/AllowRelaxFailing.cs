using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using JetBrains.Annotations;
using Osu.Patcher.Hook.Patches.Relax.Options;
using Osu.Stubs.GameModes.Play;
using Osu.Stubs.GameplayElements.Scoring;
using Osu.Stubs.Helpers;
using Osu.Stubs.Root;
using Osu.Utils.Extensions;
using Osu.Utils.IL;

namespace Osu.Patcher.Hook.Patches.Relax;

/// <summary>
///     Changes the following code in <c>osu.GameModes.Play.Player:CheckFailed()</c>
///     to enable failing while playing Relax*.
///     <br /><br />
///     Original code checks:
///     <code><![CDATA[
///         if ((mods & Mods.NoFail) <= Mods.None && !Player.Relaxing && !Player.Relaxing2 && ...)
///     ]]></code>
///     
///     We use a transpiler to remove the Relax checks, then use a prefix to conditionally skip
///     the fail check based on the setting.
/// </summary>
[OsuPatch]
[HarmonyPatch]
[UsedImplicitly]
internal static class AllowRelaxFailing
{
    private static readonly Obfuscated ObfuscatedModsStub = new(Stubs.Root.Mods.Type.Reference);

    // #=zeXZ7VnmadWamDozl0oXkDPqWT5QR:#=zwMd5KYaUmGit
    private static readonly OpCode[] Signature =
    [
        OpCodes.And,
        OpCodes.Ldc_I4_0,
        OpCodes.Cgt,
        OpCodes.Brtrue_S,
        OpCodes.Ldsfld, // ----------
        OpCodes.Brtrue_S, // No-oped (4 inst)
        OpCodes.Ldsfld,
        OpCodes.Brtrue_S, // ---------
    ];

    [UsedImplicitly]
    [HarmonyTargetMethod]
    private static MethodBase Target() => OpCodeMatcher.FindMethodBySignature(null, Signature)!;

    [UsedImplicitly]
    [HarmonyPrefix]
    private static bool Prefix()
    {
        // If the setting is disabled, skip the fail check when using Relax
        if (!RelaxOptions.AllowFailing.Value)
        {
            // Check if Relax or Autopilot is enabled
            var currentScore = Player.CurrentScore.Get();
            if (currentScore != null)
            {
                var modsObfuscated = Score.EnabledMods.Get(currentScore);
                var mods = ObfuscatedModsStub.GetValue.Invoke<int>(modsObfuscated);
                
                bool hasRelax = (mods & Stubs.Root.Mods.Relax) != 0;
                bool hasRelax2 = (mods & Stubs.Root.Mods.Relax2) != 0;
                
                if (hasRelax || hasRelax2)
                {
                    // Skip the CheckFailed method entirely when Relax is active and setting is disabled
                    return false;
                }
            }
        }
        
        // Allow the original method to run
        return true;
    }

    [UsedImplicitly]
    [HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        // Always remove the relax checks from IL so our prefix can handle it dynamically
        instructions = instructions.NoopAfterSignature(
            Signature.Take(Signature.Length - 4).ToArray(),
            4
        );

        return instructions;
    }
}