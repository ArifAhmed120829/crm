using FluentValidation;
using CRM.Application.Controllers;

namespace CRM.Application.Validators
{
    public class RenameFileRequestValidator : AbstractValidator<RenameFileRequest>
    {
        public RenameFileRequestValidator()
        {
            RuleFor(x => x.NewName)
                .NotEmpty().WithMessage("File name is required")
                .MaximumLength(255).WithMessage("File name cannot exceed 255 characters")
                .Matches(@"^[^<>:""/\\|?*]+$").WithMessage("File name contains invalid characters");
        }
    }
}
