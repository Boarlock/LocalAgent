
using LocalAgent.App;

namespace LocalAgent.Core;

public static class ModelCatalog {

    public static ModelEntry? RecommendedModel {

        get {

            int totalMem = DeviceInfo.TotalMemory;

            switch (totalMem) { 

            case 5:
                return Qwen35_4B;
            case 6:
                return Qwen35_4B;
            case 7:
                return Qwen35_4B;
            case 8:
                return Qwen35_4B;
            case 9:
                return Qwen35_4B;
            case 10:
                return Qwen35_4B;
            case 11:
                return Qwen35_4B;
            case 12:
                return Qwen35_9B;
            case 13:
                return Qwen35_9B;
            case 14:
                return Qwen35_9B;
            case 15:
                return Qwen35_9B;
            case 16:
                return Qwen35_9B;
            default:
                if (totalMem < 5) // Either not set or very low, no recommendation
                    return null;
                else
                    return Qwen35_9B;
            }
        }
    }

    // Returning 0 means we cannot give context for this model on this device, incompatible
    public static uint ContextSize(string modelId) {

        int totalMem = DeviceInfo.TotalMemory;

        if (modelId == Qwen35_4B.Id) {

            switch (totalMem) {

                case 5:
                    return 8192;
                case 6:
                    return 16384;
                case 7:
                    return 32768;
                case 8:
                    return 32768;
                case 9:
                    return 65536;
                case 10:
                    return 65536;
                case 11:
                    return 65536;
                case 12:
                    return 65536;
                case 13:
                    return 65536;
                case 14:
                    return 65536;
                case 15:
                    return 65536;
                case 16:
                    return 65536;
                default:
                    if (totalMem < 5)
                        return 0;
                    else
                        return 65536;
            }
        }
        else if (modelId == Qwen35_9B.Id) {

            switch (totalMem) {

                case 12:
                    return 32768;
                case 13:
                    return 65536;
                case 14:
                    return 65536;
                case 15:
                    return 65536;
                case 16:
                    return 65536;
                default:
                    if (totalMem < 12)
                        return 0;
                    else
                        return 65536;
            }
        }

        return 0;
    }

    // Hybrid architecture, doesn't store a conventional full-attention KV cache for every transformer layer
    // Formula used: KV bytes/token = 2 x full-attention layers x KV heads x head dimension x 2

    // 32 layers, with 8 full-attention layers. Those layers have 4 KV heads and a head dimension of 256
    // 8 x 4 x 256 x 2 x 2 = 32,768 bytes/token
    public static readonly ModelEntry Qwen35_4B = new(
        Id: "qwen_35_4b_q4km",
        FileName: "Qwen3.5-4B-Q4_K_M.gguf",
        Url: new Uri("https://huggingface.co/unsloth/Qwen3.5-4B-GGUF/resolve/e87f176479d0855a907a41277aca2f8ee7a09523/Qwen3.5-4B-Q4_K_M.gguf"),
        SizeBytes: 2_740_937_888,
        Sha256: "00fe7986ff5f6b463e62455821146049db6f9313603938a70800d1fb69ef11a4");

    // Also 32 layers, 8 full-attention layers, 4 KV heads, and a head dimension of 256.
    // 8 x 4 x 256 x 2 x 2 = 32,768 bytes/token
    public static readonly ModelEntry Qwen35_9B = new(
        Id: "qwen_35_9b_q4km",
        FileName: "Qwen3.5-9B-Q4_K_M.gguf",
        Url: new Uri("https://huggingface.co/unsloth/Qwen3.5-9B-GGUF/resolve/3885219b6810b007914f3a7950a8d1b469d598a5/Qwen3.5-9B-Q4_K_M.gguf"),
        SizeBytes: 5_680_522_464,
        Sha256: "03b74727a860a56338e042c4420bb3f04b2fec5734175f4cb9fa853daf52b7e8");
}
