using FluentValidation;
using ShortP2P.MessengerServer.Contracts;
using ShortP2P.MessengerServer.Contracts.Dtos;

namespace ShortP2P.MessengerServer.Api.Validation.Validators;

public sealed class MessageDtoValidator : AbstractValidator<MessageDto>
{
    public MessageDtoValidator()
    {
        RuleFor(x => x.MessageId).MessageId();
        RuleFor(x => x.SrcNetworkId).NetworkId("srcNetworkId");
        RuleFor(x => x.EncryptedDataBase64)
            .CiphertextBase64(MessageLimits.MaxCiphertextBytes, "encryptedDataBase64");

        RuleFor(x => x)
            .Must(HasAtLeastOneTarget)
            .WithMessage("tgtNetworkId or tgtNetworkIds is required.");

        RuleFor(x => x.TgtNetworkId)
            .NetworkId("tgtNetworkId")
            .When(x => !string.IsNullOrWhiteSpace(x.TgtNetworkId));

        RuleForEach(x => x.TgtNetworkIds)
            .NetworkId("tgtNetworkIds")
            .When(x => x.TgtNetworkIds is { Length: > 0 });

        RuleFor(x => x.RetentionClass)
            .Must(v => v is null or 0 or 1)
            .WithMessage("retentionClass must be 0 (State) or 1 (Ephemeral).");
    }

    private static bool HasAtLeastOneTarget(MessageDto dto)
    {
        if (!string.IsNullOrWhiteSpace(dto.TgtNetworkId))
            return true;
        return dto.TgtNetworkIds is { Length: > 0 } &&
               dto.TgtNetworkIds.Any(id => !string.IsNullOrWhiteSpace(id));
    }
}
