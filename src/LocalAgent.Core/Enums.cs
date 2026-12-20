
namespace LocalAgent.Core;

public enum Cycle {

    Idle,
    AssemblingPrompt,
    Generating,
    Parsing
}

public enum StatesEnum {

    Planning,
    AwaitingClarification,
    AwaitingPlanApproval,
    Executing,
    Replanning,
    Synthesizing,
    Completing,
    Done,
    Cancelled,
    Failed
}

public enum SubStatesEnum {

    SelectingStep,
    ValidatingCall,
    AwaitingApproval,
    RunningTool,
    Verifying,
    RecordingResult,
    ApplyingTable,
}

public enum ToolResult {

    None = 0,
    Ok,
    Skipped,
    Cancelled,
    Failed
}
