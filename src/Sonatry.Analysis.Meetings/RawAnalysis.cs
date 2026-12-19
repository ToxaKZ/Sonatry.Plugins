namespace Sonatry.Analysis.Meetings;

internal sealed record RawAnalysis(string Summary, RawItem[] Decisions, RawTask[] Tasks, RawItem[] OpenQuestions,
    string FollowUp, RawGoal[] Goals, RawItem[] Conflicts);
