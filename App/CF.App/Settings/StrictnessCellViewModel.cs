using System;
using CF.App.Parts;
using CF.Core.Findings;

namespace CF.App.Settings;

/// <summary>
/// A cell of the strictness table: what a push does for a word of the file under one column.
/// </summary>
internal sealed class StrictnessCellViewModel
{
    public StrictnessCellViewModel(Severity? effect, bool isInForce, bool isPreview = false, bool isAlwaysOff = false)
    {
        if(effect == Severity.Block)
        {
            Kind = EffectKind.Block;
        }
        else if(effect == Severity.Warn)
        {
            Kind = EffectKind.Warn;
        }
        else
        {
            Kind = EffectKind.Off;
        }

        IsInForce = isInForce;
        IsPreview = isPreview;
        IsAlwaysOff = isAlwaysOff;
    }

    public EffectKind Kind { get; }

    public bool IsInForce { get; }
    public bool IsPreview { get; }
    public bool IsAlwaysOff { get; }

    public string Word
    {
        get
        {
            switch(Kind)
            {
                case EffectKind.Block:
                    return "Blocks";
                case EffectKind.Warn:
                    return "Warns";
                case EffectKind.Off:
                case EffectKind.Unset:
                    return IsAlwaysOff ? "Off, always" : "Off";
                default:
                    throw new ArgumentOutOfRangeException(nameof(Kind));
            }
        }
    }

    public bool IsBlock
    {
        get { return Kind == EffectKind.Block; }
    }

    public bool IsWarn
    {
        get { return Kind == EffectKind.Warn; }
    }

    public bool IsOff
    {
        get { return Kind == EffectKind.Off; }
    }
}