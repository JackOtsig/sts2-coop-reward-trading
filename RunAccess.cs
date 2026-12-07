using HarmonyLib;
using MegaCrit.Sts2.Core.Runs;

namespace Sts2Trade;

/// <summary>
/// Getting at the run state, which is awkward because `RunManager.State` is PRIVATE
/// (`private RunState? State { get; set; }`).
///
/// Two routes, in order of preference:
///   1. `RunManager.DebugOnlyGetState()` is public and simply returns State -- but it is commented
///      "THIS IS TEMPORARY AND SHOULD ONLY BE USED IN TESTS", so it may well disappear.
///   2. The private property getter by reflection, as a fallback.
/// Resolving both up front means the mod survives whichever one is removed first, and reports
/// clearly if they both vanish.
/// </summary>
internal static class RunAccess
{
    private static System.Reflection.MethodInfo? _debugGetter;
    private static System.Reflection.MethodInfo? _propertyGetter;

    internal static bool Resolve(out string? error)
    {
        _debugGetter = AccessTools.Method(typeof(RunManager), "DebugOnlyGetState");
        _propertyGetter = AccessTools.PropertyGetter(typeof(RunManager), "State");

        if (_debugGetter is null && _propertyGetter is null)
        {
            error = "no way to read RunManager.State (neither DebugOnlyGetState nor the property)";
            return false;
        }

        error = null;
        return true;
    }

    /// <summary>The live run state, or null when no run is in progress.</summary>
    internal static IRunState? State
    {
        get
        {
            var manager = RunManager.Instance;
            if (manager is null) return null;

            try
            {
                if (_debugGetter is not null)
                    return _debugGetter.Invoke(manager, null) as IRunState;

                return _propertyGetter?.Invoke(manager, null) as IRunState;
            }
            catch (Exception ex)
            {
                Main.Logger.Warn($"Could not read the run state: {ex.Message}");
                return null;
            }
        }
    }
}
