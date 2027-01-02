using LocalAgent.App;

namespace LocalAgent.Core;

public static class ModelCatalog {

    public static ModelEntry? RecommendedModel {

        get {

            int totalMem = DeviceInfo.TotalMemory;

            return totalMem switch {

                < 7 => null,
                <= 11 => Nanbeige43_3B,
                _ => Qwen35_9B
            };
        }
    }

    // Returning 0 means we cannot give context for this model on this device, incompatible
    public static uint ContextSize(string modelId) {

        int totalMem = DeviceInfo.TotalMemory;

        if (modelId == Nanbeige43_3B.Id)
            return totalMem switch {

                < 7 => 0,
                7 => 8192,
                8 => 16384,
                9 => 24576,
                10 => 32768,
                11 => 40960,
                12 => 49152,
                13 => 57344,
                14 => 65536,
                15 => 65536,
                _ => 65536
            };

        if (modelId == Qwen35_4B.Id)
            return totalMem switch {

                < 7 => 0,
                7 => 20480,
                8 => 36864,
                9 => 53248,
                10 => 65536,
                11 => 65536,
                12 => 65536,
                13 => 65536,
                14 => 65536,
                15 => 65536,
                _ => 65536
            };

        if (modelId == Qwen35_9B.Id)
            return totalMem switch {

                < 12 => 0,
                12 => 12288,
                13 => 28672,
                14 => 45056,
                15 => 61440,
                _ => 65536
            };

        return 0;
    }

    // Looped architecture: 22 full-attention layers run twice per token, and each pass keeps its own KV cache
    // Q8_0 stores each block of 32 values in 34 bytes (1.0625 bytes per value)
    // Formula used: KV bytes/token = 2 (K and V) x layers x loops x KV heads x head dimension x 34 / 32

    // 2 x 22 x 2 x 8 x 128 x 34 / 32 = 95,744 bytes/token
    public static readonly ModelEntry Nanbeige43_3B = new(
        Id: "nanbeige_43_3b_q4km",
        FileName: "NanbeiGe4.3-3B-Q4_K_M.gguf",
        Url: new Uri("https://huggingface.co/Nanbeige/Nanbeige4.3-3B-GGUF/resolve/c7c67e71910e2bcd363d05d8808c155c9c72cea7/Nanbeige4.3-3B-Q4_K_M.gguf"),
        SizeBytes: 2_793_675_360,
        Sha256: "13e6af49c47760a4f05cb438ca6d0828ff351f937e9f3fd78ae87a54b23c67d8");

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
