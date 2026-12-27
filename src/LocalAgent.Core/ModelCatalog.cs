
namespace LocalAgent.Core;

public static class ModelCatalog {

    public static readonly ModelEntry Qwen35_2B = new(
        Id: "qwen_35_2b_q4km",
        FileName: "Qwen3.5-2B-Q4_K_M.gguf",
        Url: new Uri("https://huggingface.co/unsloth/Qwen3.5-2B-GGUF/resolve/f6d5376be1edb4d416d56da11e5397a961aca8ae/Qwen3.5-2B-Q4_K_M.gguf"),
        SizeBytes: 1_280_835_840,
        Sha256: "aaf42c8b7c3cab2bf3d69c355048d4a0ee9973d48f16c731c0520ee914699223",
        Profile: new(
            ContextSize: 4096,
            ThinkOnDecide: false,
            ManifestTokens: 1000,
            ReadTokens: 1500,
            MaxRounds: 10));

    public static readonly ModelEntry Qwen35_4B = new(
        Id: "qwen_35_4b_q4km",
        FileName: "Qwen3.5-4B-Q4_K_M.gguf",
        Url: new Uri("https://huggingface.co/unsloth/Qwen3.5-4B-GGUF/resolve/e87f176479d0855a907a41277aca2f8ee7a09523/Qwen3.5-4B-Q4_K_M.gguf"),
        SizeBytes: 2_740_937_888,
        Sha256: "00fe7986ff5f6b463e62455821146049db6f9313603938a70800d1fb69ef11a4",
        Profile: new(
            ContextSize: 8192,
            ThinkOnDecide: false,
            ManifestTokens: 2000,
            ReadTokens: 4000,
            MaxRounds: 10));

    public static readonly ModelEntry Qwen35_9B = new(
        Id: "qwen_35_9b_q4km",
        FileName: "Qwen3.5-9B-Q4_K_M.gguf",
        Url: new Uri("https://huggingface.co/unsloth/Qwen3.5-9B-GGUF/resolve/3885219b6810b007914f3a7950a8d1b469d598a5/Qwen3.5-9B-Q4_K_M.gguf"),
        SizeBytes: 5_680_522_464,
        Sha256: "03b74727a860a56338e042c4420bb3f04b2fec5734175f4cb9fa853daf52b7e8",
        Profile: new(
            ContextSize: 8192,
            ThinkOnDecide: true,
            ManifestTokens: 2000,
            ReadTokens: 4000,
            MaxRounds: 10));
}
