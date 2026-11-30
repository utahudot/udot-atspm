#region license
// Copyright 2026 Utah Departement of Transportation
// for Application - Utah.Udot.Atspm.Extensions/MoveToToolkit.cs
// 
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
// 
// http://www.apache.org/licenses/LICENSE-2.
// 
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
#endregion

using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Utah.Udot.NetStandardToolkit.Extensions;

namespace Utah.Udot.Atspm.Extensions
{
    /// <summary>
    /// Supported property and column naming conventions for exported data.
    /// </summary>
    /// <remarks>
    /// Move to <c>Utah.Udot.NetStandardToolkit.Common.PropertyCasing</c> (<c>NetStandardToolkit/Common/PropertyCasing.cs</c>).
    /// </remarks>
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum PropertyCasing
    {
        /// <summary>
        /// PascalCase naming (e.g., <c>LocationIdentifier</c>).
        /// </summary>
        PascalCase,

        /// <summary>
        /// camelCase naming (e.g., <c>locationIdentifier</c>).
        /// </summary>
        CamelCase,

        /// <summary>
        /// snake_case naming (e.g., <c>location_identifier</c>).
        /// </summary>
        SnakeCase
    }

    /// <summary>
    /// Supported timestamp formatting presets for exported data.
    /// </summary>
    /// <remarks>
    /// Move to <c>Utah.Udot.NetStandardToolkit.Common.TimestampFormat</c> (<c>NetStandardToolkit/Common/TimestampFormat.cs</c>).
    /// </remarks>
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public enum TimestampFormat
    {
        /// <summary>
        /// ISO 8601 format with fractional seconds (<c>yyyy-MM-ddTHH:mm:ss.FFFFFFF</c>).
        /// </summary>
        Iso8601,

        /// <summary>
        /// ISO 8601 format with microsecond precision (<c>yyyy-MM-ddTHH:mm:ss.ffffff</c>).
        /// </summary>
        Iso8601HighRes,

        /// <summary>
        /// SQL-friendly space-separated format with millisecond precision (<c>yyyy-MM-dd HH:mm:ss.fff</c>).
        /// </summary>
        Sql,

        /// <summary>
        /// Excel-friendly space-separated format with second precision (<c>yyyy-MM-dd HH:mm:ss</c>).
        /// </summary>
        Excel,

        /// <summary>
        /// Unix epoch timestamp in whole seconds.
        /// </summary>
        UnixSeconds,

        /// <summary>
        /// Unix epoch timestamp in milliseconds.
        /// </summary>
        UnixMilliseconds
    }

    /// <summary>
    /// Extension methods for converting and formatting <see cref="DateTime"/> and <see cref="ITimestamp"/> values.
    /// </summary>
    /// <remarks>
    /// Move to <c>Utah.Udot.NetStandardToolkit.Extensions.DateTimeExtensions</c> (<c>NetStandardToolkit/Extensions/DateTimeExtensions.cs</c>).
    /// </remarks>
    public static class DateTimeExtensions
    {
        private static readonly DateTime UnixEpoch = new(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        /// <summary>
        /// Converts a <see cref="DateTime"/> to whole Unix epoch seconds.
        /// </summary>
        /// <param name="value">The timestamp to convert.</param>
        /// <returns>Seconds since 1970-01-01T00:00:00Z.</returns>
        public static long ToUnixSeconds(this DateTime value)
        {
            var utc = value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : DateTime.SpecifyKind(value, DateTimeKind.Utc);
            return (long)(utc - UnixEpoch).TotalSeconds;
        }

        /// <summary>
        /// Converts a <see cref="DateTime"/> to Unix epoch milliseconds.
        /// </summary>
        /// <param name="value">The timestamp to convert.</param>
        /// <returns>Milliseconds since 1970-01-01T00:00:00Z.</returns>
        public static long ToUnixMilliseconds(this DateTime value)
        {
            var utc = value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : DateTime.SpecifyKind(value, DateTimeKind.Utc);
            return (long)(utc - UnixEpoch).TotalMilliseconds;
        }

        /// <summary>
        /// Formats a <see cref="DateTime"/> value according to <paramref name="format"/>.
        /// </summary>
        /// <param name="value">The timestamp to format.</param>
        /// <param name="format">The target timestamp preset.</param>
        /// <returns>The formatted string representation.</returns>
        public static string FormatTimestamp(this DateTime value, TimestampFormat format)
        {
            return format switch
            {
                TimestampFormat.Iso8601 => value.ToString("yyyy-MM-ddTHH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture),
                TimestampFormat.Iso8601HighRes => value.ToString("yyyy-MM-ddTHH:mm:ss.ffffff", CultureInfo.InvariantCulture),
                TimestampFormat.Sql => value.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture),
                TimestampFormat.Excel => value.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                TimestampFormat.UnixSeconds => value.ToUnixSeconds().ToString(CultureInfo.InvariantCulture),
                TimestampFormat.UnixMilliseconds => value.ToUnixMilliseconds().ToString(CultureInfo.InvariantCulture),
                _ => value.ToString("yyyy-MM-ddTHH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture)
            };
        }

        /// <summary>
        /// Formats the <see cref="ITimestamp.Timestamp"/> of <paramref name="value"/> according to <paramref name="format"/>.
        /// </summary>
        /// <param name="value">The timestamped instance to format.</param>
        /// <param name="format">The target timestamp preset.</param>
        /// <returns>The formatted string representation.</returns>
        public static string FormatTimestamp(this ITimestamp value, TimestampFormat format)
        {
            ArgumentNullException.ThrowIfNull(value);
            return value.Timestamp.FormatTimestamp(format);
        }
    }

    /// <summary>
    /// Extension methods for converting strings using <see cref="PropertyCasing"/>.
    /// </summary>
    /// <remarks>
    /// Move to <c>Utah.Udot.NetStandardToolkit.Extensions.StringExtensions</c> (<c>NetStandardToolkit/Extensions/StringExtensions.cs</c>)
    /// alongside <c>PropertyCasing</c> in <c>Utah.Udot.NetStandardToolkit.Common</c>.
    /// </remarks>
    public static class StringCasingExtensions
    {
        /// <summary>
        /// Converts a string into the specified <see cref="PropertyCasing"/> convention.
        /// </summary>
        /// <param name="input">The string to convert.</param>
        /// <param name="casing">Target naming convention.</param>
        /// <returns>The converted string, or <paramref name="input"/> unchanged if null or empty.</returns>
        public static string ToCase(this string input, PropertyCasing casing)
        {
            if (string.IsNullOrEmpty(input)) return input;

            return casing switch
            {
                PropertyCasing.PascalCase => input.ToPascalCase(),
                PropertyCasing.CamelCase => input.ToCamelCase(),
                PropertyCasing.SnakeCase => input.ToSnakeCase(),
                _ => input
            };
        }
    }

    /// <summary>
    /// Extension methods for mapping <see cref="PropertyCasing"/> to <see cref="System.Text.Json"/> naming policies.
    /// </summary>
    /// <remarks>
    /// Move to <c>Utah.Udot.NetStandardToolkit.Extensions.JsonExtensions</c> (<c>NetStandardToolkit/Extensions/JsonExtensions.cs</c>)
    /// alongside <c>PropertyCasing</c> in <c>Utah.Udot.NetStandardToolkit.Common</c>.
    /// </remarks>
    public static class JsonCasingExtensions
    {
        /// <summary>
        /// Maps a <see cref="PropertyCasing"/> value to the corresponding <see cref="JsonNamingPolicy"/>.
        /// </summary>
        /// <param name="casing">Target property naming convention.</param>
        /// <returns>
        /// <see cref="JsonNamingPolicy.CamelCase"/>, <see cref="JsonNamingPolicy.SnakeCaseLower"/>,
        /// or <c>null</c> for <see cref="PropertyCasing.PascalCase"/>.
        /// </returns>
        public static JsonNamingPolicy? ToJsonNamingPolicy(this PropertyCasing casing)
        {
            return casing switch
            {
                PropertyCasing.CamelCase => JsonNamingPolicy.CamelCase,
                PropertyCasing.SnakeCase => JsonNamingPolicy.SnakeCaseLower,
                _ => null
            };
        }
    }

    /// <summary>
    /// Extension methods for discovering concrete implementations of interfaces and base types across assemblies.
    /// </summary>
    /// <remarks>
    /// Move to <c>Utah.Udot.NetStandardToolkit.Extensions.TypeExtensions</c> (<c>NetStandardToolkit/Extensions/TypeExtensions.cs</c>).
    /// TODO when moving to <c>udot-netstandard-toolkit</c>:
    /// <list type="bullet">
    ///   <item><description>Refactor <c>ServiceCollectionExtensions.RegisterServicesByInterface&lt;Tinterface&gt;</c> to use <c>typeof(Tinterface).GetImplementations()</c>.</description></item>
    ///   <item><description>Refactor <c>ServiceCollectionExtensions.RegisterServicesByInterfaceAndConfiguration&lt;Tinterface, Tconfiguration&gt;</c> to use <c>typeof(Tinterface).GetImplementations()</c>.</description></item>
    ///   <item><description>Evaluate refactoring <c>TypeExtensions.ListDerivedTypes</c> and <c>TypeExtensions.ToDictionary</c> to delegate to <c>GetImplementations([type.Assembly])</c> (note: <c>GetImplementations</c> excludes abstract subclasses, whereas <c>IsSubclassOf</c> currently includes them).</description></item>
    /// </list>
    /// </remarks>
    public static class TypeDiscoveryExtensions
    {
        /// <summary>
        /// Discovers all non-abstract, non-interface types assignable to <paramref name="type"/> across the specified or currently loaded assemblies.
        /// </summary>
        /// <param name="type">The interface or base <see cref="Type"/> to search for implementations of.</param>
        /// <param name="assemblies">Optional assemblies to scan. Defaults to <see cref="AppDomain.CurrentDomain"/> loaded assemblies.</param>
        /// <returns>Concrete implementing <see cref="Type"/> instances ordered by <see cref="MemberInfo.Name"/>.</returns>
        public static IEnumerable<Type> GetImplementations(this Type type, IEnumerable<Assembly>? assemblies = null)
        {
            ArgumentNullException.ThrowIfNull(type);

            var sourceAssemblies = assemblies ?? AppDomain.CurrentDomain.GetAssemblies();

            return sourceAssemblies
                .SelectMany(a =>
                {
                    try
                    {
                        return a.GetTypes();
                    }
                    catch (ReflectionTypeLoadException ex)
                    {
                        return ex.Types.Where(t => t != null)!;
                    }
                })
                .Where(t => !t.IsInterface && !t.IsAbstract && !t.IsGenericTypeDefinition && type.IsAssignableFrom(t))
                .Distinct()
                .OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Returns the ordered CLR type names of all concrete implementations of <paramref name="type"/>.
        /// </summary>
        /// <param name="type">The interface or base <see cref="Type"/> to search for implementations of.</param>
        /// <param name="assemblies">Optional assemblies to scan. Defaults to <see cref="AppDomain.CurrentDomain"/> loaded assemblies.</param>
        /// <returns>Ordered concrete implementation type names.</returns>
        public static IEnumerable<string> GetImplementationNames(this Type type, IEnumerable<Assembly>? assemblies = null)
        {
            return type.GetImplementations(assemblies).Select(t => t.Name);
        }

        /// <summary>
        /// Instantiates each type in <paramref name="types"/> that has a public parameterless constructor and is assignable to <typeparamref name="T"/>.
        /// </summary>
        /// <typeparam name="T">The target interface or base type.</typeparam>
        /// <param name="types">Candidate concrete types (typically from <see cref="GetImplementations"/>).</param>
        /// <returns>Instantiated <typeparamref name="T"/> objects.</returns>
        public static IEnumerable<T> CreateInstances<T>(this IEnumerable<Type> types)
        {
            ArgumentNullException.ThrowIfNull(types);

            return types
                .Where(t => !t.IsInterface && !t.IsAbstract && typeof(T).IsAssignableFrom(t) && t.GetConstructor(Type.EmptyTypes) != null)
                .Select(t => (T)Activator.CreateInstance(t)!);
        }
    }
}
