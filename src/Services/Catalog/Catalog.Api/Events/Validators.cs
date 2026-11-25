using FluentValidation;

namespace Catalog.Api.Events;

public sealed class CreateVenueRequestValidator : AbstractValidator<CreateVenueRequest>
{
    public CreateVenueRequestValidator()
    {
        RuleFor(r => r.Name).NotEmpty().MaximumLength(200);
        RuleFor(r => r.City).NotEmpty().MaximumLength(100);
        RuleFor(r => r.Sections).NotEmpty().Must(s => s.Count <= 20).WithMessage("A venue can have at most 20 sections.");
        RuleForEach(r => r.Sections).ChildRules(section =>
        {
            section.RuleFor(s => s.Code).NotEmpty().Matches("^[A-Z]{1,3}$");
            section.RuleFor(s => s.Name).NotEmpty().MaximumLength(100);
            section.RuleFor(s => s.Rows).InclusiveBetween(1, 50);
            section.RuleFor(s => s.SeatsPerRow).InclusiveBetween(1, 60);
        });
    }
}

public sealed class CreateEventRequestValidator : AbstractValidator<CreateEventRequest>
{
    public CreateEventRequestValidator()
    {
        RuleFor(r => r.VenueId).NotEmpty();
        RuleFor(r => r.Name).NotEmpty().MaximumLength(200);
        RuleFor(r => r.Description).MaximumLength(2000);
        RuleFor(r => r.Prices).NotEmpty();
        RuleForEach(r => r.Prices).ChildRules(price =>
        {
            price.RuleFor(p => p.SectionCode).NotEmpty();
            price.RuleFor(p => p.Price).GreaterThan(0).PrecisionScale(10, 2, ignoreTrailingZeros: true);
        });
    }
}
