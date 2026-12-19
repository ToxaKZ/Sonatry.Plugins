namespace Sonatry.Analysis.Meetings;

internal sealed record RawTask(string Text, int[] Sources, string? Owner, string? Due);
