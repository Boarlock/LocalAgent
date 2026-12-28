
namespace LocalAgent.App;

public static class DeviceInfo {

    public static int TotalMemory { get; private set; }
    public static void SetTotalMemory(int value)
        => TotalMemory = value;
}
