namespace PolicyModule.Interfaces;

public sealed record SessionPolicyText(
    string ToolsTemplate,
    string GeneralText,
    string AgentFamilyText,
    List<string> TopicTexts
);
