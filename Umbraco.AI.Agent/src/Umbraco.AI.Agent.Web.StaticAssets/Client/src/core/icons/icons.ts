export default [
    {
        name: "icon-bot",
        keywords: ["bot", "robot", "agent", "assistant", "ai", "chatbot", "copilot", "automation"],
        groups: ["account", "communication", "development"],
        path: () => import("./icon-bot.js"),
    },
    {
        name: "icon-brain",
        keywords: ["brain", "memory", "remember", "mind", "ai", "knowledge"],
        groups: ["development"],
        path: () => import("./icon-brain.js"),
    },
];
