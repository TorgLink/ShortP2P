using System.Collections.Concurrent;
using ShortP2P.MessengerServer.Contracts;
using ShortP2P.MessengerServer.Contracts.Dtos;
using ShortP2P.MessengerServer.UseCases;
using ShortP2P.MessengerServer.UseCases.Abstractions;

namespace ShortP2P.MessengerServer.Infrastructure.Groups;

/// <summary>In-process admission allowlist + encrypted vote store + quorum tally (TRL-102).</summary>
public sealed class InMemoryGroupAdmissionStore : IGroupAdmissionStore
{
    private readonly ConcurrentDictionary<string, GroupAdmissionDto> _admissions =
        new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, QuorumSession> _sessions =
        new(StringComparer.Ordinal);
    private readonly object _gate = new();

    private static string AdmissionKey(string groupId, string networkId) =>
        groupId.Trim() + "|" + networkId.Trim();

    private static string SessionKey(string groupId, string crId) =>
        groupId.Trim() + "|" + crId.Trim();

    public Task UpsertAdmissionAsync(
        string groupId,
        string networkId,
        GroupAdmissionStatusDto status,
        string? role,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var g = RequireId(groupId, "groupId");
        var n = RequireId(networkId, "networkId");
        var dto = new GroupAdmissionDto
        {
            GroupId = g,
            NetworkId = n,
            Status = status,
            Role = string.IsNullOrWhiteSpace(role) ? null : role.Trim()
        };
        _admissions[AdmissionKey(g, n)] = dto;
        return Task.CompletedTask;
    }

    public Task<GroupAdmissionDto?> GetAdmissionAsync(
        string groupId,
        string networkId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _admissions.TryGetValue(AdmissionKey(groupId, networkId), out var dto);
        return Task.FromResult(dto);
    }

    public Task OpenQuorumAsync(OpenGroupQuorumRequest request, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(request);
        var g = RequireId(request.GroupId, "groupId");
        var cr = RequireId(request.CrId, "crId");
        var initiator = RequireId(request.InitiatorNetworkId, "initiatorNetworkId");
        var changeType = string.IsNullOrWhiteSpace(request.ChangeType)
            ? "ApproveMember"
            : request.ChangeType.Trim();
        if (changeType is not ("ApproveMember" or "DeleteMessage" or "BanMember"
            or "UnbanMember" or "SetAttachmentPolicy" or "AddMember"))
            throw UseCaseException.Validation("Unsupported quorum changeType.");
        var target = changeType == "ApproveMember"
            ? RequireId(request.TargetNetworkId, "targetNetworkId")
            : (request.TargetNetworkId?.Trim() ?? "");

        var eligible = (request.EligibleVoterNetworkIds ?? [])
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .Where(x => !string.Equals(x, initiator, StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var key = SessionKey(g, cr);
        var created = request.CreatedUtc.Kind == DateTimeKind.Utc
            ? request.CreatedUtc
            : DateTime.SpecifyKind(request.CreatedUtc, DateTimeKind.Utc);

        lock (_gate)
        {
            if (_sessions.TryGetValue(key, out var existing) && !existing.Expired)
                throw UseCaseException.Conflict("Quorum session already open for this CR.");

            _sessions[key] = new QuorumSession
            {
                GroupId = g,
                CrId = cr,
                InitiatorNetworkId = initiator,
                TargetNetworkId = target,
                ChangeType = changeType,
                EligibleVoters = eligible,
                CreatedUtc = created,
                Votes = new Dictionary<string, VoteRow>(StringComparer.Ordinal)
            };
        }

        // N=0 → auto-confirm immediately.
        if (eligible.Length == 0)
            ApplyQuorumMet(key);

        return Task.CompletedTask;
    }

    public Task<GroupQuorumStatusDto> SubmitVoteAsync(
        SubmitGroupVoteRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(request);
        var g = RequireId(request.GroupId, "groupId");
        var cr = RequireId(request.CrId, "crId");
        var voter = RequireId(request.VoterNetworkId, "voterNetworkId");
        if (string.IsNullOrWhiteSpace(request.EncryptedVoteBase64))
            throw UseCaseException.Validation("encryptedVoteBase64 is required.");

        var key = SessionKey(g, cr);
        GroupQuorumStatusDto status;
        lock (_gate)
        {
            if (!_sessions.TryGetValue(key, out var session))
                throw UseCaseException.NotFound("Quorum session not found.");

            if (IsExpired(session))
            {
                session.Expired = true;
                return Task.FromResult(ToStatus(session));
            }

            if (!session.EligibleVoters.Contains(voter, StringComparer.Ordinal) &&
                !string.Equals(voter, session.InitiatorNetworkId, StringComparison.Ordinal))
                throw UseCaseException.Forbidden("Voter is not eligible for this quorum.");

            // Initiator does not count toward N; their "vote" is the open itself.
            if (string.Equals(voter, session.InitiatorNetworkId, StringComparison.Ordinal))
                throw UseCaseException.Validation("Initiator does not cast a separate quorum vote.");

            session.Votes[voter] = new VoteRow
            {
                Approve = request.Approve,
                EncryptedVoteBase64 = request.EncryptedVoteBase64.Trim(),
                CreatedUtc = request.CreatedUtc.Kind == DateTimeKind.Utc
                    ? request.CreatedUtc
                    : DateTime.SpecifyKind(request.CreatedUtc, DateTimeKind.Utc)
            };

            status = ToStatus(session);
            if (status.QuorumMet && !session.Applied)
                ApplyQuorumMetLocked(session);
            status = ToStatus(session);
        }

        return Task.FromResult(status);
    }

    public Task<GroupQuorumStatusDto?> GetQuorumStatusAsync(
        string groupId,
        string crId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_sessions.TryGetValue(SessionKey(groupId, crId), out var session))
            return Task.FromResult<GroupQuorumStatusDto?>(null);
        lock (_gate)
        {
            if (IsExpired(session))
                session.Expired = true;
            return Task.FromResult<GroupQuorumStatusDto?>(ToStatus(session));
        }
    }

    private void ApplyQuorumMet(string key)
    {
        lock (_gate)
        {
            if (_sessions.TryGetValue(key, out var session))
                ApplyQuorumMetLocked(session);
        }
    }

    private void ApplyQuorumMetLocked(QuorumSession session)
    {
        session.Applied = true;
        if (!string.Equals(session.ChangeType, "ApproveMember", StringComparison.Ordinal))
            return;
        var admissionKey = AdmissionKey(session.GroupId, session.TargetNetworkId);
        _admissions[admissionKey] = new GroupAdmissionDto
        {
            GroupId = session.GroupId,
            NetworkId = session.TargetNetworkId,
            Status = GroupAdmissionStatusDto.Active,
            Role = "Member"
        };
    }

    private static bool IsExpired(QuorumSession session) =>
        DateTime.UtcNow - session.CreatedUtc > GroupQuorumRules.OpenCrTimeout;

    private GroupQuorumStatusDto ToStatus(QuorumSession session)
    {
        var n = session.EligibleVoters.Length;
        var required = GroupQuorumRules.RequiredApprovals(n);
        var approves = session.Votes.Values.Count(v => v.Approve);
        var expired = session.Expired || IsExpired(session);
        var met = !expired && GroupQuorumRules.IsQuorumMet(n, approves);
        GroupAdmissionDto? admission = null;
        if (!string.IsNullOrWhiteSpace(session.TargetNetworkId))
            _admissions.TryGetValue(AdmissionKey(session.GroupId, session.TargetNetworkId), out admission);
        return new GroupQuorumStatusDto
        {
            GroupId = session.GroupId,
            CrId = session.CrId,
            TargetNetworkId = string.IsNullOrWhiteSpace(session.TargetNetworkId)
                ? null
                : session.TargetNetworkId,
            EligibleVoters = n,
            RequiredApprovals = required,
            ApproveVotes = approves,
            QuorumMet = met || session.Applied,
            Expired = expired,
            TargetAdmission = admission?.Status
        };
    }

    private static string RequireId(string? value, string name)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw UseCaseException.Validation($"{name} is required.");
        return value.Trim();
    }

    private sealed class QuorumSession
    {
        public required string GroupId { get; init; }
        public required string CrId { get; init; }
        public required string InitiatorNetworkId { get; init; }
        public required string TargetNetworkId { get; init; }
        public required string ChangeType { get; init; }
        public required string[] EligibleVoters { get; init; }
        public required DateTime CreatedUtc { get; init; }
        public required Dictionary<string, VoteRow> Votes { get; init; }
        public bool Applied { get; set; }
        public bool Expired { get; set; }
    }

    private sealed class VoteRow
    {
        public required bool Approve { get; init; }
        public required string EncryptedVoteBase64 { get; init; }
        public required DateTime CreatedUtc { get; init; }
    }
}
