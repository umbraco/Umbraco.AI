using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Umbraco.AI.Core.Tests;
using Umbraco.AI.Web.Api.Management.Test.Models;
using Umbraco.AI.Web.Authorization;
using Umbraco.Cms.Core.Mapping;

namespace Umbraco.AI.Web.Api.Management.Test.Controllers;

/// <summary>
/// Controller to run a test.
/// </summary>
[ApiVersion("1.0")]
[Authorize(Policy = AIAuthorizationPolicies.ManageTestsAI)]
public class RunTestController : TestControllerBase
{
    private readonly IAITestService _testService;
    private readonly IUmbracoMapper _umbracoMapper;

    /// <summary>
    /// Initializes a new instance of the <see cref="RunTestController"/> class.
    /// </summary>
    public RunTestController(IAITestService testService, IUmbracoMapper umbracoMapper)
    {
        _testService = testService;
        _umbracoMapper = umbracoMapper;
    }

    /// <summary>
    /// Execute a test and get the execution results.
    /// Runs the default config plus all configured variations under a single execution ID.
    /// Returns per-variation metrics and aggregate metrics.
    /// Use the returned run IDs to retrieve individual run details via the test run endpoints.
    /// </summary>
    /// <param name="idOrAlias">The test ID or alias.</param>
    /// <param name="requestModel">Optional overrides for profile and context.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The test execution results with per-variation metrics.</returns>
    [HttpPost("{idOrAlias}/run")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(TestExecutionResultResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TestExecutionResultResponseModel>> RunTest(
        string idOrAlias,
        [FromBody] RunTestRequestModel? requestModel,
        CancellationToken cancellationToken = default)
    {
        // Find existing test
        AITest? existing = null;
        if (Guid.TryParse(idOrAlias, out var id))
        {
            existing = await _testService.GetTestAsync(id, cancellationToken);
        }
        if (existing is null)
        {
            existing = await _testService.GetTestByAliasAsync(idOrAlias, cancellationToken);
        }
        if (existing is null)
        {
            return NotFound(CreateProblemDetails("Test not found", "The requested test could not be found."));
        }

        // Execute the test and get execution results
        var result = await _testService.RunTestAsync(
            existing.Id,
            new AITestRunOverrides
            {
                ProfileId = requestModel?.ProfileIdOverride,
                ContextIds = requestModel?.ContextIdsOverride?.ToList(),
                GuardrailIds = requestModel?.GuardrailIdsOverride?.ToList(),
                KnowledgeSetIds = requestModel?.KnowledgeSetIdsOverride?.ToList(),
            },
            batchId: null,
            cancellationToken);

        var responseModel = _umbracoMapper.Map<TestExecutionResultResponseModel>(result)!;
        return Ok(responseModel);
    }
}
