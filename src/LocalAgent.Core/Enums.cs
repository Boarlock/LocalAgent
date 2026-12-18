
namespace LocalAgent.Core;

public enum StatesEnum {

    Idle = 0,
    Intake,
    Planning,
    AwaitingClarification,
    AwaitingPlanApproval,
    Executing,
    Replanning,
    Synthesizing,
    Completing,
    Terminal
}

public enum SubStatesEnum {

    None = 0,

    AssemblingPrompt,
    Generating,
    Parsing,

    RetryingParse,

    SelectingStep,
    ValidatingCall,
    AwaitingApproval,
    RunningTool,
    Verifying,
    RecordingResult,
    ApplyingTable,

    Done,
    Cancelled,
    Failed
}

public enum ToolResult {

    None = 0,
    Ok,
    Skipped,
    Cancelled,
    Failed
}
