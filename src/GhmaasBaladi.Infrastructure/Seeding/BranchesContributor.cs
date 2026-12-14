using GhmaasBaladi.Domain.Branches;
using GhmaasBaladi.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GhmaasBaladi.Infrastructure.Seeding;

/// <summary>Registers the real Ghmaas Baladi branches (all in Amman) on a database that has none yet.</summary>
internal sealed partial class BranchesContributor(AppDbContext db, ILogger<BranchesContributor> logger) : ISeedContributor
{
    private static readonly (string Name, string City, string Code, string Hours)[] Real =
    [
        ("طبربور", "عمّان · دوار الدبابة", "TAB-01", "11 ص – 2/3 ص"),
        ("شارع مكة", "عمّان · مجمع الداوود", "MKH-01", "10 ص – 2/3 ص"),
        ("المدينة المنورة", "عمّان · شارع المدينة المنورة", "MAD-01", "12 م – 6 ص"),
    ];

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        if (await db.Branches.AnyAsync(cancellationToken))
        {
            return;
        }

        foreach (var (name, city, code, hours) in Real)
        {
            var branch = Branch.Create(name, city, code).Value;
            branch.SetOpeningHours(hours);
            db.Branches.Add(branch);
        }

        await db.SaveChangesAsync(cancellationToken);
        LogCreated(logger, Real.Length);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Registered {Count} branches")]
    private static partial void LogCreated(ILogger logger, int count);
}
