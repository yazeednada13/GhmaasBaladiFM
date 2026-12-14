using FluentValidation;
using GhmaasBaladi.Application.Abstractions;
using GhmaasBaladi.Domain.Auditing;
using GhmaasBaladi.Domain.Branches;
using GhmaasBaladi.Domain.Common;

namespace GhmaasBaladi.Application.Branches;

public sealed record BranchDto(Guid Id, string Name, string? City, string Code, bool IsActive, string? OpeningHours);

public sealed record SaveBranchRequest(string Name, string? City, string Code, bool IsActive = true, string? OpeningHours = null);

public sealed class BranchService(
    IBranchRepository branches,
    IAuditLog audit,
    IUnitOfWork unitOfWork,
    IValidator<SaveBranchRequest> validator,
    TimeProvider clock)
{
    public async Task<IReadOnlyList<BranchDto>> ListAsync(CancellationToken cancellationToken) =>
        [.. (await branches.ListAsync(cancellationToken)).Select(ToDto)];

    public async Task<Result<BranchDto>> CreateAsync(SaveBranchRequest request, string actor, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var created = Branch.Create(request.Name, request.City, request.Code);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var branch = created.Value;
        if (branch.SetOpeningHours(request.OpeningHours) is { IsFailure: true } badHours)
        {
            return badHours.Error;
        }

        if (await branches.CodeExistsAsync(branch.Code, null, cancellationToken))
        {
            return ApplicationErrors.BranchCodeTaken;
        }

        if (!request.IsActive)
        {
            branch.Deactivate();
        }

        branches.Add(branch);
        return await SaveAsync(branch, actor, "branch.create", $"Added branch {branch.Code}.", cancellationToken);
    }

    /// <summary>Updates name, city, opening hours and active flag. The code is the branch's identity and cannot change.</summary>
    public async Task<Result<BranchDto>> UpdateAsync(
        Guid id,
        SaveBranchRequest request,
        string actor,
        CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var branch = await branches.GetAsync(id, cancellationToken);
        if (branch is null)
        {
            return ApplicationErrors.BranchNotFound;
        }

        var updated = branch.UpdateDetails(request.Name, request.City);
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        if (branch.SetOpeningHours(request.OpeningHours) is { IsFailure: true } badHours)
        {
            return badHours.Error;
        }

        if (request.IsActive)
        {
            branch.Activate();
        }
        else
        {
            branch.Deactivate();
        }

        return await SaveAsync(branch, actor, "branch.update", $"Updated branch {branch.Code}.", cancellationToken);
    }

    public async Task<Result> DeleteAsync(Guid id, string actor, CancellationToken cancellationToken)
    {
        var branch = await branches.GetAsync(id, cancellationToken);
        if (branch is null)
        {
            return ApplicationErrors.BranchNotFound;
        }

        branches.Remove(branch);
        var saved = await SaveAsync(branch, actor, "branch.delete", $"Deleted branch {branch.Code}.", cancellationToken);
        return saved.IsFailure ? saved.Error : Result.Success();
    }

    private async Task<Result<BranchDto>> SaveAsync(
        Branch branch,
        string actor,
        string action,
        string details,
        CancellationToken cancellationToken)
    {
        audit.Record(AuditEntry.Record(actor, action, nameof(Branch), branch.Id, details, clock.GetUtcNow()));
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (ConcurrencyConflictException)
        {
            return ApplicationErrors.BranchCodeTaken;
        }

        return ToDto(branch);
    }

    private static BranchDto ToDto(Branch b) => new(b.Id, b.Name, b.City, b.Code, b.IsActive, b.OpeningHours);
}

public sealed class SaveBranchValidator : AbstractValidator<SaveBranchRequest>
{
    public SaveBranchValidator()
    {
        RuleFor(r => r.Name).NotEmpty().MaximumLength(Branch.NameMaxLength);
        RuleFor(r => r.City).MaximumLength(Branch.CityMaxLength);
        RuleFor(r => r.OpeningHours).MaximumLength(Branch.OpeningHoursMaxLength);
        RuleFor(r => r.Code)
            .NotEmpty()
            .Must(code => Branch.NormalizeCode(code) is not null)
            .WithMessage("Use 3–24 letters, digits and hyphens, for example AMM-MADINA.");
    }
}
