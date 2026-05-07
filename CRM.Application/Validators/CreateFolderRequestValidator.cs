using FluentValidation;
using CRM.Application.Services.FileManagement.DTOs;

namespace CRM.Application.Validators
{
    public class CreateFolderRequestValidator : AbstractValidator<CreateFolderRequest>
    {
        public CreateFolderRequestValidator()
        {
            RuleFor(x => x.Name)
                .NotEmpty().WithMessage("Folder name is required")
                .MaximumLength(255).WithMessage("Folder name cannot exceed 255 characters")
                .Matches(@"^[^<>:""/\\|?*]+$").WithMessage("Folder name contains invalid characters");
        }
    }
}
