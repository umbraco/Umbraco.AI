# Pending specs for `media-resource-text`

Every test is pending (`Skip = "Pending"` / `it.skip("pending: ...")`). They live here so the working
tree stays clean until the build starts. Each builder task copies its files to the same relative path
under the repo root, removes the pending markers for the criteria the task covers, and makes them pass.

The two harness files hold no tests. They carry every guessed constructor shape in one place, so a
builder fixes one file when the real signatures differ.

| Spec file | Story | PLAN task that copies it in |
|---|---|---|
| `Umbraco.AI/tests/Umbraco.AI.Tests.Unit/Media/MediaTextHarness.cs` (helper) | MT1-MT4, MT7 | T4 |
| `Umbraco.AI/tests/Umbraco.AI.Tests.Unit/Contexts/ResourceTypes/MediaResourceTypeHarness.cs` (helper) | MT1, MT3, MT10, MT11 | T8 |
| `Umbraco.AI/tests/Umbraco.AI.Tests.Unit/FileProcessing/ChatPdfAttachmentTests.cs` (AC6 part) | MT8 | T2 (AC6), T15 (AC1-AC5) |
| `Umbraco.AI/tests/Umbraco.AI.Tests.Unit/FileProcessing/PdfFileProcessingHandlerTests.cs` | MT4 | T3 |
| `Umbraco.AI/tests/Umbraco.AI.Tests.Unit/Media/AIMediaExtensionResolverPdfTests.cs` | MT1 (AC2) | T3 |
| `Umbraco.AI/tests/Umbraco.AI.Tests.Unit/Media/AIMediaTextFreshnessTests.cs` | MT2 | T4 (AC1-AC4), T6 (AC5) |
| `Umbraco.AI/tests/Umbraco.AI.Tests.Unit/Media/AIMediaTextFailureTests.cs` | MT3 | T4 (AC1, AC3, AC5, AC6), T8 (AC2, AC4, AC7) |
| `Umbraco.AI/tests/Umbraco.AI.Tests.Unit/Repositories/EFCoreAIMediaTextRepositoryTests.cs` | MT2 | T5 |
| `Umbraco.AI/tests/Umbraco.AI.Tests.Integration/Migrations/AddMediaTextMigrationTests.cs` | MT14 (AC1) | T5 (set the migration id; add the two ProjectReferences) |
| `Umbraco.AI/tests/Umbraco.AI.Tests.Integration/MediaTextServiceResolutionTests.cs` | MT1, MT2 | T7 |
| `Umbraco.AI/tests/Umbraco.AI.Tests.Unit/Contexts/ResourceTypes/MediaResourceTypeFileContentTests.cs` | MT1 | T8 |
| `Umbraco.AI/tests/Umbraco.AI.Tests.Unit/Contexts/ResourceTypes/ResourceTypeMeasureTests.cs` | MT10, MT11 | T9 (MT11), T10 (MT10) |
| `Umbraco.AI/tests/Umbraco.AI.Tests.Unit/Contexts/AIContextProcessorCapTests.cs` | MT5 | T11 |
| `Umbraco.AI/tests/Umbraco.AI.Tests.Unit/Tools/Context/GetContextResourceToolPagingTests.cs` | MT6 | T12 |
| `Umbraco.AI/tests/Umbraco.AI.Tests.Unit/EntityAdapter/Adapters/MediaEntityAdapterFileTextTests.cs` | MT7 | T13 |
| `Umbraco.AI/tests/Umbraco.AI.Tests.Unit/Providers/CapabilityInputSupportTests.cs` | MT9 (AC4) | T14 |
| `Umbraco.AI/tests/Umbraco.AI.Tests.Unit/Api/Management/ContextResourceTypes/ContextResourceTypeMeasureControllerTests.cs` | MT10, MT11 | T16 |
| `Umbraco.AI.Anthropic/tests/Umbraco.AI.Anthropic.Tests.Unit/AnthropicInputSupportTests.cs` | MT9 (AC1) | T18 |
| `Umbraco.AI.OpenAI/tests/Umbraco.AI.OpenAI.Tests.Unit/OpenAIInputSupportTests.cs` | MT9 (AC2) | T19 |
| `Umbraco.AI.Google/tests/Umbraco.AI.Google.Tests.Unit/GoogleInputSupportTests.cs` | MT9 (AC3) | T20 |
| `Umbraco.AI/src/Umbraco.AI.Web.StaticAssets/Client/src/context/components/resource-list/resource-options-modal.element.test.ts` | MT10, MT11, MT12, MT13 | T22 (MT11), T23 (MT10), T24 (MT12), T25 (MT13) |

## Not expressible as a spec

- MT14 AC2 (restore beside ExaminePDF) and AC3 (both read a PDF): a package restore and an upload on a
  test site. Covered by T28 as a smoke step.
- MT14 AC1 across lines: one line can't see the others. The migration spec pins the id recorded in
  `BUILD-LOG.md` on each line; the ports keep it.

## Test counts

125 test methods in 19 spec files (a theory counts once). The two harness files hold none.
