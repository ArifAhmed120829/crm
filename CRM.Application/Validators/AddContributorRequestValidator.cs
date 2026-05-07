using FluentValidation;
using CRM.Application.Controllers;
using CRM.Core.Enums;

namespace CRM.Application.Validators
{
    public class AddContributorRequestValidator : AbstractValidator<AddContributorRequest>
    {
        public AddContributorRequestValidator()
        {
            RuleFor(x => x.UserId)
                .NotEmpty().WithMessage("User ID is required");

            RuleFor(x => x.Role)
                .Must(role => Enum.IsDefined(typeof(FolderRole), role))
                .WithMessage("Invalid role. Must be 1 (Can Edit) or 2 (View Only)");
        }
    }
}
