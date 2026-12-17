using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Nexodus_Back.Core.Exceptions;
using Nexodus_Back.Infrastructure.Configuration;
using Nexodus_Back.Infrastructure.Serialization;

namespace Nexodus_Back.Infrastructure.Services;

/// <summary>
/// Shared helper for invoking Google Gemini <c>generateContent</c> JSON endpoints
/// with header-based API key authentication, current-generation model fallback,
/// and structured error diagnostics.
/// </summary>
public static class GeminiApiHelper
{
    private const string HttpClientName = "GeminiVision";

    private static readonly string[] DefaultFallbackModels =
    [
        "gemini-3.5-flash-lite",
        "gemini-3.1-flash-lite",
        "gemini-4-hydrogen"
    ];

    public static void EnsureApiKeyConfigured(GeminiOptions options, ILogger? logger = null)
    {
        if (options is null || string.IsNullOrWhiteSpace(options.ApiKey))
        {
            logger?.LogError("Servicio de IA no disponible: falta configurar GEMINI_API_KEY en el servidor.");
            throw new ValidationException("El servicio de IA no está disponible temporalmente por configuración del servidor.");
        }
    }

    /// <summary>
    /// Validates that <see cref="GeminiOptions.ApiKey"/> is present before issuing an API call.
    /// </summary>
    /// <param name="options">Gemini configuration options.</param>
    /// <param name="errorMessage">User-facing validation message if the API key is missing.</param>
    public static void EnsureApiKeyConfigured(GeminiOptions options, string errorMessage)
    {
        if (options is null || string.IsNullOrWhiteSpace(options.ApiKey))
        {
            throw new ValidationException(errorMessage);
        }
    }

    /// <summary>
    /// Sends a single text prompt to Gemini and extracts the returned JSON payload.
    /// </summary>
    public static Task<string> GenerateJsonTextAsync(
        IHttpClientFactory httpClientFactory,
        GeminiOptions options,
        ILogger logger,
        string prompt,
        string operationName,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(prompt);
        var parts = new object[] { new { text = prompt } };
        return GenerateJsonContentAsync(httpClientFactory, options, logger, parts, operationName, cancellationToken);
    }

    /// <summary>
    /// Sends multimodal content parts to Gemini requesting <c>application/json</c> output
    /// and extracts the JSON string from the first candidate response.
    /// </summary>
    public static async Task<string> GenerateJsonContentAsync(
        IHttpClientFactory httpClientFactory,
        GeminiOptions options,
        ILogger logger,
        object[] parts,
        string operationName,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(httpClientFactory);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(parts);

        var apiKey = options.ApiKey.Trim().Trim('"', '\'');
        var candidateModels = BuildCandidateModels(options.Model);

        var requestBody = new
        {
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts
                }
            },
            generationConfig = new
            {
                responseMimeType = "application/json"
            }
        };

        var client = httpClientFactory.CreateClient(HttpClientName);
        var jsonPayload = JsonSerializer.Serialize(requestBody);

        HttpStatusCode? lastStatus = null;
        string? lastErrorDetail = null;
        string? successfulResponseBody = null;

        for (var i = 0; i < candidateModels.Count; i++)
        {
            var candidateModel = candidateModels[i];
            var endpoint = $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(candidateModel)}:generateContent";

            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
                request.Headers.TryAddWithoutValidation("x-goog-api-key", apiKey);
                request.Content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");

                using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
                var responseBody = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

                if (response.IsSuccessStatusCode)
                {
                    successfulResponseBody = responseBody;
                    logger.LogInformation("Gemini completó '{Operation}' exitosamente con el modelo '{Model}'.", operationName, candidateModel);
                    break;
                }

                lastStatus = response.StatusCode;
                var errorInfo = ParseGeminiError(responseBody);
                lastErrorDetail = errorInfo.Message;

                if (IsApiKeyOrAuthError(response.StatusCode, errorInfo))
                {
                    logger.LogError(
                        "Gemini API rechazó la clave configurada en GEMINI_API_KEY al ejecutar '{Operation}' (HTTP {Status}, Reason: {Reason}, StatusText: {ApiStatus}, Message: {Message}).",
                        operationName,
                        (int)response.StatusCode,
                        errorInfo.Reason ?? "N/A",
                        errorInfo.Status ?? "N/A",
                        errorInfo.Message ?? responseBody);

                    throw new ValidationException(
                        "El servicio de IA no pudo autenticarse con el proveedor en este momento. Intenta más tarde.");
                }

                var hasMoreModels = i < candidateModels.Count - 1;
                if (ShouldFallbackToNextModel(response.StatusCode, errorInfo) && hasMoreModels)
                {
                    logger.LogWarning(
                        "Gemini API devolvió HTTP {Status} con el modelo '{Model}' ({Reason}: {Message}). Probando modelo de respaldo...",
                        response.StatusCode,
                        candidateModel,
                        errorInfo.Reason ?? errorInfo.Status ?? "ModelFallback",
                        errorInfo.Message ?? "Sin detalle");

                    await Task.Delay(350, cancellationToken).ConfigureAwait(false);
                    continue;
                }

                logger.LogWarning(
                    "Gemini API devolvió HTTP {Status} con el modelo '{Model}' en '{Operation}' ({Reason}: {Message}).",
                    response.StatusCode,
                    candidateModel,
                    operationName,
                    errorInfo.Reason ?? errorInfo.Status ?? "Error",
                    errorInfo.Message ?? responseBody);

                if (response.StatusCode == HttpStatusCode.ServiceUnavailable || response.StatusCode == (HttpStatusCode)429)
                {
                    throw new ValidationException(
                        "Los servidores de Google Gemini están experimentando alta demanda momentáneamente. " +
                        "Por favor vuelve a intentar en unos segundos.");
                }

                throw new ValidationException($"No se pudo completar {operationName} con el proveedor de IA ({(int)response.StatusCode}).");
            }
            catch (ValidationException)
            {
                throw;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Fallo de conexión al invocar Gemini con el modelo '{Model}' en '{Operation}'.", candidateModel, operationName);
                if (i < candidateModels.Count - 1)
                {
                    await Task.Delay(350, cancellationToken).ConfigureAwait(false);
                }
            }
        }

        if (string.IsNullOrWhiteSpace(successfulResponseBody))
        {
            if (lastStatus == HttpStatusCode.ServiceUnavailable || lastStatus == (HttpStatusCode)429)
            {
                throw new ValidationException(
                    "Los servidores de Google Gemini están experimentando alta demanda momentáneamente. " +
                    "Por favor vuelve a intentar en unos segundos.");
            }

            var statusText = lastStatus?.ToString() ?? "Error de conexión";
            var detailSuffix = !string.IsNullOrWhiteSpace(lastErrorDetail) ? $" ({lastErrorDetail})" : string.Empty;
            throw new ValidationException($"No se pudo completar {operationName} con Gemini ({statusText}){detailSuffix}. Intenta nuevamente.");
        }

        return ExtractCandidateJson(successfulResponseBody, operationName);
    }

    private static List<string> BuildCandidateModels(string? configuredModel)
    {
        var primaryModel = string.IsNullOrWhiteSpace(configuredModel)
            ? DefaultFallbackModels[0]
            : configuredModel.Trim();

        var candidateModels = new List<string> { primaryModel };
        foreach (var fallback in DefaultFallbackModels)
        {
            if (!candidateModels.Contains(fallback, StringComparer.OrdinalIgnoreCase))
            {
                candidateModels.Add(fallback);
            }
        }

        return candidateModels;
    }

    private static string ExtractCandidateJson(string responseBody, string operationName)
    {
        using var doc = JsonDocument.Parse(responseBody);
        var root = doc.RootElement;

        if (!root.TryGetProperty("candidates", out var candidates) || candidates.GetArrayLength() == 0)
        {
            throw new ValidationException($"Google Gemini no generó respuesta para {operationName}.");
        }

        var firstCandidate = candidates[0];
        if (!firstCandidate.TryGetProperty("content", out var content) ||
            !content.TryGetProperty("parts", out var parts) ||
            parts.GetArrayLength() == 0 ||
            !parts[0].TryGetProperty("text", out var textElement))
        {
            throw new ValidationException($"Respuesta incompleta recibida desde Google Gemini para {operationName}.");
        }

        var textContent = textElement.GetString();
        if (string.IsNullOrWhiteSpace(textContent))
        {
            throw new ValidationException($"Respuesta vacía recibida desde Google Gemini para {operationName}.");
        }

        return AiJsonSanitizer.ExtractJson(textContent);
    }

    private static bool IsApiKeyOrAuthError(HttpStatusCode statusCode, GeminiErrorInfo errorInfo)
    {
        if (statusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            return true;
        }

        if (string.Equals(errorInfo.Reason, "API_KEY_INVALID", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(errorInfo.Reason, "API_KEY_SERVICE_BLOCKED", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return !string.IsNullOrWhiteSpace(errorInfo.Message) &&
               (errorInfo.Message.Contains("API key not valid", StringComparison.OrdinalIgnoreCase) ||
                errorInfo.Message.Contains("API_KEY_INVALID", StringComparison.OrdinalIgnoreCase));
    }

    private static bool ShouldFallbackToNextModel(HttpStatusCode statusCode, GeminiErrorInfo errorInfo)
    {
        if (statusCode == HttpStatusCode.ServiceUnavailable ||
            statusCode == (HttpStatusCode)429 ||
            statusCode == HttpStatusCode.NotFound ||
            (int)statusCode >= 500)
        {
            return true;
        }

        if (statusCode == HttpStatusCode.BadRequest && !string.IsNullOrWhiteSpace(errorInfo.Message))
        {
            return errorInfo.Message.Contains("model", StringComparison.OrdinalIgnoreCase) &&
                   (errorInfo.Message.Contains("not found", StringComparison.OrdinalIgnoreCase) ||
                    errorInfo.Message.Contains("not supported", StringComparison.OrdinalIgnoreCase) ||
                    errorInfo.Message.Contains("deprecated", StringComparison.OrdinalIgnoreCase));
        }

        return false;
    }

    private static GeminiErrorInfo ParseGeminiError(string responseBody)
    {
        if (string.IsNullOrWhiteSpace(responseBody))
        {
            return default;
        }

        try
        {
            using var doc = JsonDocument.Parse(responseBody);
            if (!doc.RootElement.TryGetProperty("error", out var errorElem))
            {
                return default;
            }

            var message = errorElem.TryGetProperty("message", out var msgElem) ? msgElem.GetString() : null;
            var status = errorElem.TryGetProperty("status", out var statusElem) ? statusElem.GetString() : null;
            string? reason = null;

            if (errorElem.TryGetProperty("details", out var detailsElem) && detailsElem.ValueKind == JsonValueKind.Array)
            {
                foreach (var detail in detailsElem.EnumerateArray())
                {
                    if (detail.TryGetProperty("reason", out var reasonElem))
                    {
                        reason = reasonElem.GetString();
                        if (!string.IsNullOrWhiteSpace(reason))
                        {
                            break;
                        }
                    }
                }
            }

            return new GeminiErrorInfo(status, message, reason);
        }
        catch (JsonException)
        {
            return default;
        }
    }

    private readonly record struct GeminiErrorInfo(string? Status, string? Message, string? Reason);
}
