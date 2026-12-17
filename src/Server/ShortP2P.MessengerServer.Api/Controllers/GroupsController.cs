using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShortP2P.MessengerServer.Api.Extensions;
using ShortP2P.MessengerServer.Contracts;
using ShortP2P.MessengerServer.Contracts.Dtos;
using ShortP2P.MessengerServer.UseCases;
using ShortP2P.MessengerServer.UseCases.Groups;

namespace ShortP2P.MessengerServer.Api.Controllers;

[ApiController]
[Authorize]
[Route($"{ApiRoutes.Prefix}/groups")]
public sealed class GroupsController(
    OpenGroupQuorumUseCase openQuorum,
    SubmitGroupVoteUseCase submitVote,
    GetGroupQuorumStatusUseCase getQuorumStatus,
    UpsertGroupAdmissionUseCase upsertAdmission,
    GetGroupAdmissionUseCase getAdmission) : ControllerBase
{
    [HttpPost("quorum/open")]
    public async Task<IActionResult> OpenQuorumAsync(
        [FromBody] OpenGroupQuorumRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var caller = HttpContext.RequireNetworkId();
            if (!string.Equals(request.InitiatorNetworkId, caller, StringComparison.Ordinal))
                throw UseCaseException.Unauthorized("initiatorNetworkId must match the authenticated client.");

            await openQuorum.ExecuteAsync(request, cancellationToken).ConfigureAwait(false);
            return Accepted();
        }
        catch (UseCaseException ex)
        {
            return this.ToApiErrorResult(ex);
        }
    }

    [HttpPost("quorum/vote")]
    public async Task<IActionResult> VoteAsync(
        [FromBody] SubmitGroupVoteRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var caller = HttpContext.RequireNetworkId();
            if (!string.Equals(request.VoterNetworkId, caller, StringComparison.Ordinal))
                throw UseCaseException.Unauthorized("voterNetworkId must match the authenticated client.");

            var status = await submitVote.ExecuteAsync(request, cancellationToken).ConfigureAwait(false);
            return Ok(status);
        }
        catch (UseCaseException ex)
        {
            return this.ToApiErrorResult(ex);
        }
    }

    [HttpGet("quorum/status")]
    public async Task<IActionResult> QuorumStatusAsync(
        [FromQuery] string groupId,
        [FromQuery] string crId,
        CancellationToken cancellationToken)
    {
        try
        {
            _ = HttpContext.RequireNetworkId();
            var status = await getQuorumStatus.ExecuteAsync(groupId, crId, cancellationToken)
                .ConfigureAwait(false);
            if (status == null)
                throw UseCaseException.NotFound("Quorum session not found.");
            return Ok(status);
        }
        catch (UseCaseException ex)
        {
            return this.ToApiErrorResult(ex);
        }
    }

    [HttpPost("admission")]
    public async Task<IActionResult> UpsertAdmissionAsync(
        [FromBody] UpsertGroupAdmissionRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var caller = HttpContext.RequireNetworkId();
            // Bootstrap: caller may only upsert self as Owner/Active, or Active Owner/Admin for others.
            if (!string.Equals(request.NetworkId, caller, StringComparison.Ordinal))
            {
                var actor = await getAdmission.ExecuteAsync(request.GroupId, caller, cancellationToken)
                    .ConfigureAwait(false);
                if (actor == null || actor.Status != GroupAdmissionStatusDto.Active ||
                    (actor.Role is not ("Owner" or "Admin")))
                    throw UseCaseException.Forbidden("Only Active Owner/Admin may upsert another member.");
            }

            await upsertAdmission.ExecuteAsync(request, cancellationToken).ConfigureAwait(false);
            return Accepted();
        }
        catch (UseCaseException ex)
        {
            return this.ToApiErrorResult(ex);
        }
    }

    [HttpGet("admission/lookup")]
    public async Task<IActionResult> LookupAdmissionAsync(
        [FromQuery] string groupId,
        [FromQuery] string networkId,
        CancellationToken cancellationToken)
    {
        try
        {
            _ = HttpContext.RequireNetworkId();
            var dto = await getAdmission.ExecuteAsync(groupId, networkId, cancellationToken)
                .ConfigureAwait(false);
            if (dto == null)
                throw UseCaseException.NotFound("Admission not found.");
            return Ok(dto);
        }
        catch (UseCaseException ex)
        {
            return this.ToApiErrorResult(ex);
        }
    }
}
