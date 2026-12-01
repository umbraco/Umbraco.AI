import { beforeEach, describe, expect, it, vi } from "vitest";
import { of } from "@umbraco-cms/backoffice/external/rxjs";

const invoke = vi.fn();
vi.mock("./property-value-operation.client.js", () => ({
    invokePropertyValueOperation: (...a: unknown[]) => invoke(...a),
}));

import { PropertyValueOperationToolBase } from "./property-value-tool-base.js";

type Variant = { name?: string; culture?: string | null; state?: string | null };

class TestTool extends PropertyValueOperationToolBase {
    constructor(
        private readonly adapterContext: unknown,
        private readonly culture?: string,
    ) {
        super({
            getHostElement: () => document.createElement("div"),
            addUmbController: () => {},
            removeUmbController: () => {},
        } as never);
    }
    // Bypass the context API: hand back the fake adapter context.
    override getContext = (async () => this.adapterContext) as never;
    protected buildOperation() {
        return {
            operation: "SetValue" as const,
            path: ["body"],
            variant: this.culture ? { culture: this.culture, segment: null } : undefined,
        };
    }
}

function setup(opts: {
    variants?: Variant[] | null;
    active?: string | null;
    culture?: string;
    propertyVaries?: boolean;
    isNew?: boolean;
}) {
    const applyValueChange = vi.fn(async () => ({ success: true }));
    const workspace = {
        getValues: () => [],
        getContentTypeUnique: () => "ct",
        getIsNew: () => opts.isNew ?? false,
        getName: () => "Page",
        variants: opts.variants === null || opts.variants === undefined ? undefined : of(opts.variants),
        splitView: {
            getActiveVariants: () => (opts.active === undefined ? [] : [{ culture: opts.active, segment: null }]),
        },
        structure: {
            getPropertyStructureByAlias: async () => ({
                variesByCulture: opts.propertyVaries ?? true,
                variesBySegment: false,
            }),
        },
    };
    const adapter = {
        getSelectedEntity: () => ({ workspaceContext: workspace }),
        applyValueChange,
    };
    return { tool: new TestTool(adapter, opts.culture), applyValueChange };
}

const sv: Variant = { name: "Hem", culture: "sv-SE", state: "Draft" };

describe("PropertyValueOperationToolBase variant check", () => {
    beforeEach(() => {
        invoke.mockReset();
        invoke.mockResolvedValue({ success: true, newRootValue: { x: 1 } });
    });

    it("refuses when the open editor variant was not created", async () => {
        const { tool, applyValueChange } = setup({
            variants: [sv, { culture: "en-US", name: "" }],
            active: "en-US",
        });
        const result = JSON.parse(await tool.execute({}));
        expect(result.error.code).toBe("variant-not-created");
        expect(invoke).not.toHaveBeenCalled();
        expect(applyValueChange).not.toHaveBeenCalled();
    });

    it("refuses an explicit culture the page does not have, and lists the cultures it has", async () => {
        const { tool } = setup({ variants: [sv], active: "sv-SE", culture: "en-US" });
        const result = JSON.parse(await tool.execute({}));
        expect(result.error.code).toBe("variant-not-created");
        expect(result.error.message).toContain("sv-SE");
        expect(result.error.message).toContain("update_umbraco_content");
    });

    it("says so when no language version is saved", async () => {
        const { tool } = setup({ variants: [{ culture: "en-US", name: "", state: "NotCreated" }], active: "en-US" });
        const result = JSON.parse(await tool.execute({}));
        expect(result.error.message).toContain("no saved language versions");
    });

    it("allows a saved variant, matching culture case-insensitively", async () => {
        const { tool, applyValueChange } = setup({ variants: [sv], active: "sv-SE", culture: "SV-se" });
        const result = JSON.parse(await tool.execute({}));
        expect(result.success).toBe(true);
        expect(applyValueChange).toHaveBeenCalled();
    });

    it("does not refuse a new document whose variant has no saved state", async () => {
        const { tool } = setup({
            variants: [{ culture: "en-US", name: "", state: null }],
            active: "en-US",
            isNew: true,
        });
        expect(JSON.parse(await tool.execute({})).success).toBe(true);
    });

    it("does not refuse when no variant has a saved state, even if not flagged new", async () => {
        const { tool } = setup({ variants: [{ culture: "en-US", name: "", state: null }], active: "en-US" });
        expect(JSON.parse(await tool.execute({})).success).toBe(true);
    });

    it("still refuses a saved document that has another saved culture", async () => {
        const { tool } = setup({
            variants: [sv, { culture: "en-US", name: "", state: null }],
            active: "en-US",
        });
        expect(JSON.parse(await tool.execute({})).error.code).toBe("variant-not-created");
    });

    it("leaves an invariant document alone", async () => {
        const { tool } = setup({ variants: [{ culture: null, name: "Page", state: "Draft" }], active: null });
        expect(JSON.parse(await tool.execute({})).success).toBe(true);
    });

    it("does not block when the workspace exposes no variants", async () => {
        const { tool } = setup({ variants: null, active: "en-US" });
        expect(JSON.parse(await tool.execute({})).success).toBe(true);
    });

    it("does not block an invariant property write with no culture target on a culture document", async () => {
        const { tool } = setup({ variants: [sv], propertyVaries: false });
        expect(JSON.parse(await tool.execute({})).success).toBe(true);
    });
});
