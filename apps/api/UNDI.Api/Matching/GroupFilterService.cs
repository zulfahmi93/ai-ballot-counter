using UNDI.Api.Persistence.Entities;
using UNDI.Api.Persistence.Enums;

namespace UNDI.Api.Matching;

/// <summary>
/// In-memory mirror of the SQL helper <c>candidate_eligible_for_category</c>.
/// See <c>supabase/migrations/001_init.sql</c>. Eligibility rule (strict):
///   category.RequiredGroup is null
///   OR candidate.Groups is empty
///   OR category.RequiredGroup ∈ candidate.Groups
/// Permissive mode returns all candidates unfiltered.
/// </summary>
public static class GroupFilterService
{
    public static IReadOnlyList<Candidate> GetEligibleCandidates(
        Category category,
        IEnumerable<Candidate> candidates,
        GroupPolicy policy)
    {
        ArgumentNullException.ThrowIfNull(category);
        ArgumentNullException.ThrowIfNull(candidates);

        if (policy == GroupPolicy.Permissive)
        {
            return candidates as IReadOnlyList<Candidate> ?? candidates.ToList();
        }

        // Strict: SQL helper rule — null required_group OR empty groups OR
        // required_group ∈ candidate.groups.
        if (category.RequiredGroup is null)
        {
            return candidates as IReadOnlyList<Candidate> ?? candidates.ToList();
        }

        return candidates
            .Where(c => (c.Groups?.Length ?? 0) == 0
                        || c.Groups!.Contains(category.RequiredGroup))
            .ToList();
    }
}
