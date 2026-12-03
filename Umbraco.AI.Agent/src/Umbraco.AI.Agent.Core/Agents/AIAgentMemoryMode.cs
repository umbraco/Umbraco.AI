namespace Umbraco.AI.Agent.Core.Agents;

/// <summary>
/// How much of a user's memory an agent uses. Saved by name in the agent config JSON.
/// </summary>
public enum AIAgentMemoryMode
{
    /// <summary>
    /// The agent has no memory block and no memory tools.
    /// </summary>
    Off = 0,

    /// <summary>
    /// The agent remembers work memories only (the user's memories in this agent's space).
    /// </summary>
    Work = 1,

    /// <summary>
    /// The agent also uses what the user has said about themselves.
    /// </summary>
    WorkAndPerson = 2
}
