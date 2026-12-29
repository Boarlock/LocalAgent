
using LocalAgent.App;

namespace LocalAgent.Core;

public static class ModelCatalog {

    public static ModelEntry? RecommendedModel {

        get {
            switch (DeviceInfo.TotalMemory) { 

            case 3:
                return Qwen35_2B;
            case 4:
                return Qwen35_2B;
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
                if (DeviceInfo.TotalMemory < 3) // Either not set or very low, no recommendation
                    return null;
                else
                    return Qwen35_9B;
            }
        }
    }

    // Returning 0 means we cannot give context for this model on this device, aka, incompatible
    public static uint ContextSize(string modelId) {

        if (modelId == Qwen35_2B.Id) {

            switch (DeviceInfo.TotalMemory) {

                case 3:
                    return 8192;
                case 4:
                    return 16384;
                case 5:
                    return 32768;
                case 6:
                    return 65536;
                case 7:
                    return 65536;
                case 8:
                    return 65536;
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
                    if (DeviceInfo.TotalMemory < 3)
                        return 0;
                    else
                        return 65536;
            }
        }

        if (modelId == Qwen35_4B.Id) {

            switch (DeviceInfo.TotalMemory) {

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
                    if (DeviceInfo.TotalMemory < 5)
                        return 0;
                    else
                        return 65536;
            }
        }

        if (modelId == Qwen35_9B.Id) {

            switch (DeviceInfo.TotalMemory) {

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
                    if (DeviceInfo.TotalMemory < 12)
                        return 0;
                    else
                        return 65536;
            }
        }

        return 0;
    }

    // Hybrid architecture, doesn't store a conventional full-attention KV cache for every transformer layer
    // Formula used: KV bytes/token = 2 x full-attention layers x KV heads x head dimension x 2

    // 24 layers, with 6 full-attention layers. Those full-attention layers have 2 KV heads and a head dimension of 256
    // 6 x 2 x 256 x 2 x 2 = 12,288 bytes/token
    public static readonly ModelEntry Qwen35_2B = new(
        Id: "qwen_35_2b_q4km",
        FileName: "Qwen3.5-2B-Q4_K_M.gguf",
        Url: new Uri("https://huggingface.co/unsloth/Qwen3.5-2B-GGUF/resolve/f6d5376be1edb4d416d56da11e5397a961aca8ae/Qwen3.5-2B-Q4_K_M.gguf"),
        SizeBytes: 1_280_835_840,
        Sha256: "aaf42c8b7c3cab2bf3d69c355048d4a0ee9973d48f16c731c0520ee914699223");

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
