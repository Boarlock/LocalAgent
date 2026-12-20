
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

    Ok,
    PermissionDenied,
    InvalidURI,
    Cancelled,
    DatabaseFailure,
    RemoteFailure,
    OutOfMemory,
    GeneralFailure
}

public enum DirectoryStatus {

    Unknown,
    True,
    False
}
