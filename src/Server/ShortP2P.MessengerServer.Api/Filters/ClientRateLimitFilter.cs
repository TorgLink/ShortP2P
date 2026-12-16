using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using ShortP2P.MessengerServer.Api.Extensions;
using ShortP2P.MessengerServer.Contracts.Dtos;
using ShortP2P.MessengerServer.UseCases;
using ShortP2P.MessengerServer.UseCases.ClientRateLimit;

namespace ShortP2P.MessengerServer.Api.Filters;

/// <summary>
/// Applies per-NetworkId RPM limit (§2 №35) to authenticated client requests.
/// Skips anonymous endpoints and long-poll inbox holds.
/// </summary>
public sealed class ClientRateLimitFilter(ClientRateLimitGuard guard) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (context.HttpContext.User.Identity?.IsAuthenticated == true &&
            !IsExcluded(context))
        {
            try
            {
                var networkId = context.HttpContext.RequireNetworkId();
                await guard.EnsureAllowedAsync(networkId, context.HttpContext.RequestAborted)
                    .ConfigureAwait(false);
            }
            catch (UseCaseException ex) when (ex.Code == "TooManyRequests")
            {
                if (ex.RetryAfterSeconds is int retryAfter and > 0)
                {
                    context.HttpContext.Response.Headers.RetryAfter =
                        retryAfter.ToString(CultureInfo.InvariantCulture);
                }

                context.Result = new ObjectResult(new ApiError { Code = ex.Code, Message = ex.Message })
                {
                    StatusCode = StatusCodes.Status429TooManyRequests
                };
                return;
            }
            catch
            {
                // Missing claims: let the action fail with its own auth checks.
            }
        }

        await next().ConfigureAwait(false);
    }

    private static bool IsExcluded(ActionExecutingContext context)
    {
        var path = context.HttpContext.Request.Path.Value ?? "";
        // Long-poll is a held connection, not a flood vector for group put storms.
        if (path.Contains("/events/poll", StringComparison.OrdinalIgnoreCase))
            return true;
        if (path.Contains("/bot_client_interaction/wait_for_messages", StringComparison.OrdinalIgnoreCase))
            return true;
        if (path.Contains("/bot_server_interaction/wait_for_income_messages", StringComparison.OrdinalIgnoreCase))
            return true;
        return false;
    }
}
