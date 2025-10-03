using System.Collections.Generic;
using JetBrains.Annotations;
using Osu.Stubs.GameModes.Options;
using Osu.Stubs.Wrappers;

namespace Osu.Patcher.Hook.Patches.Relax.Options;

[UsedImplicitly]
internal class RelaxOptions : PatchOptions
{
    public override IEnumerable<object> CreateOptions() =>
    [
        CreateAllowFailingOption(),
    ];

    public override void Load(Settings config)
    {
        AllowFailing.Value = config.AllowRelaxFailing;
    }

    public override void Save(Settings config)
    {
        config.AllowRelaxFailing = AllowFailing.Value;
    }

    #region Options Creation

    private static object CreateAllowFailingOption() => OptionCheckbox.Constructor.Invoke([
        /* title: */ "Allow failing with Relax",
        /* tooltip: */ "Enables failing when using Relax/Autopilot mods.",
        /* binding: */ AllowFailing.Bindable,
        /* onChange: */ null,
    ]);

    #endregion

    #region Bindables

    public static readonly BindableWrapper<bool> AllowFailing =
        new(BindableType.Bool, false, Settings.Default.AllowRelaxFailing);

    #endregion
}
