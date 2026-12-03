namespace Umbraco.AI.Web;

/// <summary>
/// Defines constants for the Umbraco AI Management API.
/// </summary>
public class Constants
{
    /// <summary>
    /// Defines the root namespace for the application.
    /// </summary>
    public const string AppNamespaceRoot = "Umbraco.AI";

    /// <summary>
    /// Defines constants for the AI Management API.
    /// </summary>
    public static class ManagementApi
    {
        /// <summary>
        /// The API root path.
        /// </summary>
        public const string BackofficePath = "/ai/management/api";

        /// <summary>
        /// The API title.
        /// </summary>

        public const string ApiTitle = "Umbraco AI Management API";

        /// <summary>
        /// The API name.
        /// </summary>
        public const string ApiName = "ai-management";

        /// <summary>
        /// The namespace prefix for AI Management API.
        /// </summary>
        public const string ApiNamespacePrefix = $"{AppNamespaceRoot}.Web.Api.Management";

        /// <summary>
        /// Defines constants for different feature areas within the Management API.
        /// </summary>
        public static class Feature
        {
            /// <summary>
            /// Defines constants for Connection features.
            /// </summary>
            public static class Connection
            {
                /// <summary>
                /// The route segment for Connection features.
                /// </summary>
                public const string RouteSegment = "connections";

                /// <summary>
                /// The Swagger group name for Connection features.
                /// </summary>
                public const string GroupName = "Connections";
            }

            /// <summary>
            /// Defines constants for Profile features.
            /// </summary>
            public static class Profile
            {
                /// <summary>
                /// The route segment for Profile features.
                /// </summary>
                public const string RouteSegment = "profiles";

                /// <summary>
                /// The Swagger group name for Profile features.
                /// </summary>
                public const string GroupName = "Profiles";
            }

            /// <summary>
            /// Defines constants for Capability features.
            /// </summary>
            public static class Capability
            {
                /// <summary>
                /// The route segment for Capability features.
                /// </summary>
                public const string RouteSegment = "capabilities";

                /// <summary>
                /// The Swagger group name for Capability features.
                /// </summary>
                public const string GroupName = "Capabilities";
            }

            /// <summary>
            /// Defines constants for Provider features.
            /// </summary>
            public static class Provider
            {
                /// <summary>
                /// The route segment for Provider features.
                /// </summary>
                public const string RouteSegment = "providers";

                /// <summary>
                /// The Swagger group name for Provider features.
                /// </summary>
                public const string GroupName = "Providers";
            }

            /// <summary>
            /// Defines constants for Speech-to-Text features.
            /// </summary>
            public static class SpeechToText
            {
                /// <summary>
                /// The route segment for Speech-to-Text features.
                /// </summary>
                public const string RouteSegment = "speech-to-text";

                /// <summary>
                /// The Swagger group name for Speech-to-Text features.
                /// </summary>
                public const string GroupName = "Speech To Text";
            }

            /// <summary>
            /// Defines constants for Image Generation features.
            /// </summary>
            public static class ImageGeneration
            {
                /// <summary>
                /// The route segment for Image Generation features.
                /// </summary>
                public const string RouteSegment = "image-generation";

                /// <summary>
                /// The Swagger group name for Image Generation features.
                /// </summary>
                public const string GroupName = "Image Generation";
            }

            /// <summary>
            /// Defines constants for Decision features.
            /// </summary>
            public static class Decision
            {
                /// <summary>
                /// The route segment for Decision features.
                /// </summary>
                public const string RouteSegment = "decision";

                /// <summary>
                /// The Swagger group name for Decision features.
                /// </summary>
                public const string GroupName = "Decision";
            }

            /// <summary>
            /// Defines constants for Extraction features.
            /// </summary>
            public static class Extraction
            {
                /// <summary>
                /// The route segment for Extraction features.
                /// </summary>
                public const string RouteSegment = "extraction";

                /// <summary>
                /// The Swagger group name for Extraction features.
                /// </summary>
                public const string GroupName = "Extraction";
            }

            /// <summary>
            /// Defines constants for Embedding features.
            /// </summary>
            public static class Embedding
            {
                /// <summary>
                /// The route segment for Embedding features.
                /// </summary>
                public const string RouteSegment = "embeddings";

                /// <summary>
                /// The Swagger group name for Embedding features.
                /// </summary>
                public const string GroupName = "Embeddings";
            }

            /// <summary>
            /// Defines constants for Chat features.
            /// </summary>
            public static class Chat
            {
                /// <summary>
                /// The route segment for Chat features.
                /// </summary>
                public const string RouteSegment = "chat";

                /// <summary>
                /// The Swagger group name for Chat features.
                /// </summary>
                public const string GroupName = "Chat";
            }

            /// <summary>
            /// Defines constants for Context features.
            /// </summary>
            public static class Context
            {
                /// <summary>
                /// The route segment for Context features.
                /// </summary>
                public const string RouteSegment = "contexts";

                /// <summary>
                /// The Swagger group name for Context features.
                /// </summary>
                public const string GroupName = "Contexts";
            }

            /// <summary>
            /// Defines constants for Resource Type features.
            /// </summary>
            public static class ContextResourceTypes
            {
                /// <summary>
                /// The route segment for Context features.
                /// </summary>
                public const string RouteSegment = "context-resource-types";

                /// <summary>
                /// The Swagger group name for Context features.
                /// </summary>
                public const string GroupName = "Context Resource Types";
            }

            /// <summary>
            /// Defines constants for Knowledge Set features.
            /// </summary>
            public static class KnowledgeSets
            {
                /// <summary>
                /// The route segment for Knowledge Set features.
                /// </summary>
                public const string RouteSegment = "knowledge-sets";

                /// <summary>
                /// The Swagger group name for Knowledge Set features.
                /// </summary>
                public const string GroupName = "Knowledge Sets";
            }

            /// <summary>
            /// Defines constants for AuditLog features.
            /// </summary>
            public static class AuditLog
            {
                /// <summary>
                /// The route segment for AuditLog features.
                /// </summary>
                public const string RouteSegment = "audit-logs";

                /// <summary>
                /// The Swagger group name for AuditLog features.
                /// </summary>
                public const string GroupName = "Audit Logs";
            }

            /// <summary>
            /// Defines constants for Analytics features.
            /// </summary>
            public static class Analytics
            {
                /// <summary>
                /// The route segment for Analytics features.
                /// </summary>
                public const string RouteSegment = "analytics";

                /// <summary>
                /// The Swagger group name for Analytics features.
                /// </summary>
                public const string GroupName = "Analytics";
            }

            /// <summary>
            /// Defines constants for Personal Context features.
            /// </summary>
            public static class PersonalContext
            {
                /// <summary>
                /// The route segment for Personal Context features.
                /// </summary>
                public const string RouteSegment = "personal-context";

                /// <summary>
                /// The Swagger group name for Personal Context features.
                /// </summary>
                public const string GroupName = "Personal Context";
            }

            /// <summary>
            /// Defines constants for User Data features.
            /// </summary>
            public static class UserData
            {
                /// <summary>
                /// The route segment for User Data features.
                /// </summary>
                public const string RouteSegment = "users";

                /// <summary>
                /// The Swagger group name for User Data features.
                /// </summary>
                public const string GroupName = "User Data";
            }

            /// <summary>
            /// Defines constants for Settings features.
            /// </summary>
            public static class Settings
            {
                /// <summary>
                /// The route segment for Settings features.
                /// </summary>
                public const string RouteSegment = "settings";

                /// <summary>
                /// The Swagger group name for Settings features.
                /// </summary>
                public const string GroupName = "Settings";
            }

            /// <summary>
            /// Defines constants for Version History features.
            /// </summary>
            public static class Versioning
            {
                /// <summary>
                /// The route segment for Version History features.
                /// </summary>
                public const string RouteSegment = "versions";

                /// <summary>
                /// The Swagger group name for Version History features.
                /// </summary>
                public const string GroupName = "Versions";
            }

            /// <summary>
            /// Defines constants for Test features.
            /// </summary>
            public static class Test
            {
                /// <summary>
                /// The route segment for Test features.
                /// </summary>
                public const string RouteSegment = "tests";

                /// <summary>
                /// The Swagger group name for Test features.
                /// </summary>
                public const string GroupName = "Tests";
            }

            /// <summary>
            /// Defines constants for Guardrail features.
            /// </summary>
            public static class Guardrail
            {
                /// <summary>
                /// The route segment for Guardrail features.
                /// </summary>
                public const string RouteSegment = "guardrails";

                /// <summary>
                /// The Swagger group name for Guardrail features.
                /// </summary>
                public const string GroupName = "Guardrails";
            }

            /// <summary>
            /// Defines constants for Tools features.
            /// </summary>
            public static class Tools
            {
                /// <summary>
                /// The route segment for Tools features.
                /// </summary>
                public const string RouteSegment = "tools";

                /// <summary>
                /// The Swagger group name for Tools features.
                /// </summary>
                public const string GroupName = "Tools";
            }

            /// <summary>
            /// Defines constants for Property Value Operation features.
            /// </summary>
            public static class PropertyValueOperation
            {
                /// <summary>
                /// The route segment for Property Value Operation features.
                /// </summary>
                public const string RouteSegment = "property-value-operation";

                /// <summary>
                /// The Swagger group name for Property Value Operation features.
                /// </summary>
                public const string GroupName = "Property Value Operations";
            }
        }
    }
}
