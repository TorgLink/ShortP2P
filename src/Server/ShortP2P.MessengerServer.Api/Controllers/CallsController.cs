using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShortP2P.MessengerServer.Api.Calls;
using ShortP2P.MessengerServer.Api.Extensions;
using ShortP2P.MessengerServer.Contracts;
using ShortP2P.MessengerServer.Contracts.Dtos.Calls;
using ShortP2P.MessengerServer.Domain;
using ShortP2P.MessengerServer.UseCases;
using ShortP2P.MessengerServer.UseCases.Presence;

namespace ShortP2P.MessengerServer.Api.Controllers;

[ApiController]
[Authorize]
[Route($"{ApiRoutes.Prefix}/calls")]
public sealed class CallsController(
    CallService calls,
    GetClientPresencesUseCase presences) : ControllerBase
{
    [HttpPost("invite")]
    public async Task<IActionResult> InviteAsync(
        [FromBody] CallInviteRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var caller = HttpContext.RequireNetworkId();
            var target = request.TargetNetworkId.Trim();
            var online = (await presences.ExecuteAsync(cancellationToken).ConfigureAwait(false))
                .Any(p => string.Equals(p.NetworkId, target, StringComparison.Ordinal) &&
                          p.Status == ClientOnlineStatus.Online);
            if (!online)
                throw UseCaseException.PeerOffline("The called subscriber is not online on this server.");
            return Ok(calls.Invite(caller, request));
        }
        catch (UseCaseException ex)
        {
            return this.ToApiErrorResult(ex);
        }
    }

    [HttpGet("pending")]
    public IActionResult Pending()
    {
        try
        {
            var caller = HttpContext.RequireNetworkId();
            return Ok(calls.GetPendingInvites(caller));
        }
        catch (UseCaseException ex)
        {
            return this.ToApiErrorResult(ex);
        }
    }

    [HttpPost("accept")]
    public IActionResult Accept([FromBody] CallAcceptRequest request)
    {
        try
        {
            return Ok(calls.Accept(HttpContext.RequireNetworkId(), request));
        }
        catch (UseCaseException ex)
        {
            return this.ToApiErrorResult(ex);
        }
    }

    [HttpPost("reject")]
    public IActionResult Reject([FromBody] CallRejectRequest request)
    {
        try
        {
            return Ok(calls.Reject(HttpContext.RequireNetworkId(), request));
        }
        catch (UseCaseException ex)
        {
            return this.ToApiErrorResult(ex);
        }
    }

    [HttpGet("state")]
    public IActionResult State([FromQuery] string callId)
    {
        try
        {
            return Ok(calls.GetState(HttpContext.RequireNetworkId(), callId));
        }
        catch (UseCaseException ex)
        {
            return this.ToApiErrorResult(ex);
        }
    }

    [HttpPost("end")]
    public IActionResult End([FromBody] CallEndRequest request)
    {
        try
        {
            return Ok(calls.End(HttpContext.RequireNetworkId(), request.CallId));
        }
        catch (UseCaseException ex)
        {
            return this.ToApiErrorResult(ex);
        }
    }

    [HttpPost("rate")]
    public IActionResult Rate([FromBody] CallRateChangeRequest request)
    {
        try
        {
            return Ok(calls.ChangeRate(HttpContext.RequireNetworkId(), request));
        }
        catch (UseCaseException ex)
        {
            return this.ToApiErrorResult(ex);
        }
    }

    [HttpPost("recording")]
    public IActionResult Recording([FromBody] CallRecordingRequest request)
    {
        try
        {
            return Ok(calls.SetRecording(HttpContext.RequireNetworkId(), request));
        }
        catch (UseCaseException ex)
        {
            return this.ToApiErrorResult(ex);
        }
    }
}
