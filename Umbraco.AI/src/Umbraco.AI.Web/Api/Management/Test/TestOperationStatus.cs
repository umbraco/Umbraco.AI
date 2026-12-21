namespace Umbraco.AI.Web.Api.Management.Test;

/// <summary>
/// Represents the status of a test operation.
/// </summary>
public enum TestOperationStatus
{
    /// <summary>
    /// The operation succeeded.
    /// </summary>
    Success,

    /// <summary>
    /// The test was not found.
    /// </summary>
    NotFound,

    /// <summary>
    /// A test with the same alias already exists.
    /// </summary>
    DuplicateAlias,

    /// <summary>
    /// The specified test type is invalid.
    /// </summary>
    InvalidTestType,

    /// <summary>
    /// The specified target is invalid.
    /// </summary>
    InvalidTarget,

    /// <summary>
    /// The run count is invalid (must be at least 1).
    /// </summary>
    InvalidRunCount,

    /// <summary>
    /// The test feature config JSON is empty or invalid.
    /// </summary>
    InvalidTestFeatureConfig,

    /// <summary>
    /// The operation was cancelled by a notification handler.
    /// </summary>
    Cancelled,

    /// <summary>
    /// Two or more graders in the test share the same ID.
    /// </summary>
    DuplicateGraderId,

    /// <summary>
    /// Two or more variations in the test share the same ID.
    /// </summary>
    DuplicateVariationId,
}
