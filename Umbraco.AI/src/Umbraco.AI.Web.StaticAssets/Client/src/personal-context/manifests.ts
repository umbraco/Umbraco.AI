import type { ManifestUserProfileApp } from "@umbraco-cms/backoffice/current-user";

const yourAiUserProfileApp: ManifestUserProfileApp = {
    type: "userProfileApp",
    alias: "Uai.UserProfileApp.YourAi",
    name: "Your AI User Profile App",
    weight: 200,
    element: () => import("./user-profile-app/your-ai-user-profile-app.element.js"),
    meta: {
        label: "#uaiPersonalContext_yourAiHeadline",
        pathname: "your-ai",
    },
};

export const personalContextManifests: Array<UmbExtensionManifest> = [yourAiUserProfileApp];
