import { defineConfig } from "vitest/config";
import { resolve } from "node:path";

// CI (Azure Pipelines sets TF_BUILD) also writes a JUnit report so the pipeline
// can publish frontend test results alongside the .NET ones.
const isCI = Boolean(process.env.TF_BUILD || process.env.CI);

export default defineConfig({
    test: {
        // @umbraco-ui/uui imports a bare directory, which Node's ESM resolver rejects, so it and the
        // backoffice have to be transformed by Vite rather than externalised.
        server: { deps: { inline: [/@umbraco-ui\//, /@umbraco-cms\//] } },
        environment: "happy-dom",
        // `@umbraco-ai/core` has no runtime entry in node resolution (only a types rollup), so alias it
        // to its public `exports.ts`, which `@umbraco-ai/agent` imports at runtime.
        alias: {
            "@umbraco-ai/core": resolve(
                __dirname,
                "../../../../Umbraco.AI/src/Umbraco.AI.Web.StaticAssets/Client/src/exports.ts",
            ),
        },
        include: ["src/**/*.test.ts"],
        reporters: isCI ? ["default", "junit"] : ["default"],
        outputFile: { junit: "./test-results/junit.xml" },
    },
});
