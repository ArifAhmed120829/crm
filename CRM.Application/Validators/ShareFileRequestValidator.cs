using FluentValidation;
using CRM.Application.Services.FileManagement.DTOs;

namespace CRM.Application.Validators
{
    public class ShareFileRequestValidator : AbstractValidator<ShareFileRequest>
    {
        public ShareFileRequestValidator()
        {
            RuleFor(x => x.FileId)
                .NotEmpty().WithMessage("File ID is required");

            RuleFor(x => x.Recipients)
                .NotEmpty().WithMessage("At least one recipient is required")
                .Must(recipients => recipients != null && recipients.Any())
                .WithMessage("At least one recipient is required");

            RuleForEach(x => x.Recipients).ChildRules(recipient =>
            {
                recipient.RuleFor(r => r.UserId)
                    .NotEmpty().WithMessage("Recipient user ID is required");

                recipient.RuleFor(r => r.CanView)
                    .NotNull().WithMessage("CanView permission must be specified");

                recipient.RuleFor(r => r.CanDownload)
                    .NotNull().WithMessage("CanDownload permission must be specified");
            });

            RuleFor(x => x.Message)
                .MaximumLength(500).WithMessage("Message cannot exceed 500 characters");
        }
    }
}
