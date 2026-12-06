using System;
using System.ClientModel;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Threading.Tasks;
using Azure;
using Changsta.Ai.Interface.Api.Errors;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Changsta.Ai.Interface.Api.Middleware
{
    public sealed class GlobalExceptionMiddleware
    {
        // The middleware writes the body itself rather than going through MVC, so it needs its own
        // camelCase policy to match the casing controllers emit.
        private static readonly JsonSerializerOptions ProblemJsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        };

        private readonly RequestDelegate _next;
        private readonly ILogger<GlobalExceptionMiddleware> _logger;

        public GlobalExceptionMiddleware(
            RequestDelegate next,
            ILogger<GlobalExceptionMiddleware> logger)
        {
            _next = next ?? throw new ArgumentNullException(nameof(next));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task InvokeAsync(HttpContext context)
        {
            if (context is null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            string correlationId = context.TraceIdentifier;

            using (_logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId }))
            {
                try
                {
                    await _next(context).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
                {
                    // Request was aborted by the client — no response needed.
                    return;
                }
                catch (Exception ex)
                {
                    LogUnhandledException(ex);

                    if (context.Response.HasStarted)
                    {
                        // The response is already on the wire — rethrow so the server aborts
                        // rather than emitting a truncated body with a misleading status.
                        throw;
                    }

                    int statusCode = GetStatusCode(ex);

                    context.Response.StatusCode = statusCode;
                    context.Response.ContentType = "application/problem+json";

                    ProblemDetails problem = ApiProblem.Create(
                        statusCode,
                        GetSafeMessage(statusCode),
                        correlationId);

                    problem.Instance = context.Request.Path;

                    string json = JsonSerializer.Serialize(problem, ProblemJsonOptions);

                    await context.Response.WriteAsync(json).ConfigureAwait(false);
                }
            }
        }

        private static int GetStatusCode(Exception ex)
        {
            if (ex is ArgumentException)
            {
                return StatusCodes.Status400BadRequest;
            }

            if (ex is HttpRequestException or TimeoutException)
            {
                return StatusCodes.Status503ServiceUnavailable;
            }

            // OpenAI (ClientResultException) and Azure Storage (RequestFailedException) failures are
            // only "unavailable" when the upstream is: throttled, timed out, erroring or unreachable.
            // Other statuses (a storage 403 or 404, an OpenAI 400 or 401) are our bug or misconfiguration
            // and stay 500 so they are not hidden behind a retryable status.
            if (IsTransientUpstreamFailure(ex))
            {
                return StatusCodes.Status503ServiceUnavailable;
            }

            return StatusCodes.Status500InternalServerError;
        }

        private static bool IsTransientUpstreamFailure(Exception ex)
        {
            // When every retry fails without a response (connection refused, DNS, reset), both SDKs
            // throw an AggregateException holding one exception per attempt rather than a single one.
            if (ex is AggregateException aggregate)
            {
                return aggregate.InnerExceptions.Count > 0
                    && aggregate.InnerExceptions.All(IsTransientUpstreamFailure);
            }

            return ex switch
            {
                ClientResultException clientResult => IsTransientUpstreamStatus(clientResult.Status),
                RequestFailedException requestFailed => IsTransientUpstreamStatus(requestFailed.Status),
                HttpRequestException or TimeoutException => true,
                _ => false,
            };
        }

        // Status 0 means no response was received (connection or transport failure).
        private static bool IsTransientUpstreamStatus(int status) =>
            status == 0
            || status == StatusCodes.Status408RequestTimeout
            || status == StatusCodes.Status429TooManyRequests
            || status >= StatusCodes.Status500InternalServerError;

        private static string GetSafeMessage(int statusCode)
        {
            if (statusCode == StatusCodes.Status400BadRequest)
            {
                return "Invalid request.";
            }

            if (statusCode == StatusCodes.Status503ServiceUnavailable)
            {
                return "Service temporarily unavailable.";
            }

            return "An unexpected error occurred.";
        }

        private void LogUnhandledException(Exception ex)
        {
            try
            {
                _logger.LogError(ex, "Unhandled exception.");
            }
            catch (Exception loggingFailure)
            {
                // Capturing exception detail can itself fail — production has produced a
                // BadImageFormatException raised inside this handler, which suppressed the
                // log line entirely. Fall back to a detail-free record so the failure is
                // never silent, and never let logging cost the caller its error response.
                try
                {
                    _logger.LogError(
                        "Unhandled exception could not be logged with detail. Original type: {OriginalType}. Logging failure: {LoggingFailureType}.",
                        ex.GetType().FullName,
                        loggingFailure.GetType().FullName);
                }
                catch (Exception)
                {
                    // Logging is unavailable; returning a correlated error response matters more.
                }
            }
        }
    }
}