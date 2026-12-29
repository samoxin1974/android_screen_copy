namespace ScrcpyStudio.Models;

/// <summary>A simple label/value pair used by drop-down lists.</summary>
public sealed class ChoiceItem
{
    public string Label { get; init; } = "";
    public string Value { get; init; } = "";
    public string Hint { get; init; } = "";

    public override string ToString() => Label;
}

/// <summary>An Android app that can be launched on the virtual display.</summary>
public sealed class AppItem
{
    public string Label { get; init; } = "";
    public string Package { get; init; } = "";
    public bool IsSystem { get; init; }
    public bool IsPlaceholder { get; init; }

    public override string ToString()
    {
        if (IsPlaceholder) return Label;
        return $"{Label}  ·  {Package}";
    }
}
