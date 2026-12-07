using Market.Domain.Entities.Appointments;
using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Ratings.DentistRatings.Commands.Upsert;

public sealed class UpsertDentistRatingCommandValidator : AbstractValidator<UpsertDentistRatingCommand>
{
    public UpsertDentistRatingCommandValidator()
    {
        RuleFor(x => x.Score)
            .InclusiveBetween(DentistRatingEntity.Constraints.ScoreMin, DentistRatingEntity.Constraints.ScoreMax)
            .WithMessage($"Ocjena mora biti od {DentistRatingEntity.Constraints.ScoreMin} do {DentistRatingEntity.Constraints.ScoreMax}.");


        RuleFor(x => x.Comment)
            .MaximumLength(DentistRatingEntity.Constraints.CommentMaxLength)
            .WithMessage($"Komentar može imati najviše {DentistRatingEntity.Constraints.CommentMaxLength} znakova.");
    }
}
