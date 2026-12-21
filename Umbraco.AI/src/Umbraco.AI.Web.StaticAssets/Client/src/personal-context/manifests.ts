import type { ManifestUserProfileApp } from "@umbraco-cms/backoffice/current-user";

// Below every CMS profile app (History is the lowest, at 100), so the AI apps sit together at the end.
const yourAiUserProfileApp: ManifestUserProfileApp = {
    type: "userProfileApp",
    alias: "Uai.UserProfileApp.YourAi",
    name: "Your AI User Profile App",
    weight: 20,
    element: () => import("./user-profile-app/your-ai-user-profile-app.element.js"),
    meta: {
        label: "#uaiPersonalContext_yourAiHeadline",
        pathname: "your-ai",
    },
};

export const personalContextManifests: Array<UmbExtensionManifest> = [yourAiUserProfileApp];
