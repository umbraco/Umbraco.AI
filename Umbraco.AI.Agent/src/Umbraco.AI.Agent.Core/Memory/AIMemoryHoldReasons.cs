namespace Umbraco.AI.Agent.Core.Memory;

/// <summary>
/// The reasons the built-in save checks give, stored in <see cref="AIMemory.HoldReason"/>.
/// </summary>
internal static class AIMemoryHoldReasons
{
    public const string Secret = "secret";
    public const string EchoesContent = "echoes-content";
    public const string InstructionLike = "instruction-like";
    public const string SharedAfterContent = "shared-after-content";
    public const string PersonalInShared = "personal-in-shared";
}
