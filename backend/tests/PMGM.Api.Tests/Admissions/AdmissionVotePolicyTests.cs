using PMGM.Api.Modules.Admissions;
using Xunit;

namespace PMGM.Api.Tests.Admissions;

public sealed class AdmissionVotePolicyTests
{
    [Theory]
    [InlineData(9, 6, 3, true)]
    [InlineData(9, 5, 4, false)]
    [InlineData(10, 7, 3, true)]
    [InlineData(3, 2, 1, true)]
    [InlineData(3, 1, 2, false)]
    [InlineData(1, 1, 0, true)]
    public void ThirdDegreeOpenVote_requires_two_thirds_of_present_masters(int present, int favor, int against, bool approved)
    {
        var result = AdmissionVotePolicy.EvaluateThirdDegreeOpenVote(present, favor, against);
        Assert.True(result.IsValid);
        Assert.Equal(approved, result.Approved);
    }

    [Fact]
    public void ThirdDegreeOpenVote_counts_abstentions_as_present_but_not_in_favor()
    {
        var result = AdmissionVotePolicy.EvaluateThirdDegreeOpenVote(9, 5, 1);
        Assert.True(result.IsValid);
        Assert.False(result.Approved);
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(5, 4, 2)]
    [InlineData(5, -1, 2)]
    public void ThirdDegreeOpenVote_rejects_inconsistent_counts(int present, int favor, int against)
        => Assert.False(AdmissionVotePolicy.EvaluateThirdDegreeOpenVote(present, favor, against).IsValid);

    [Theory]
    [InlineData(12, 12, 0, true)]
    [InlineData(12, 10, 2, true)]
    [InlineData(12, 9, 3, false)]
    [InlineData(12, 0, 12, false)]
    public void FirstDegreeBallot_rejects_with_three_or_more_black_ballots(int participants, int white, int black, bool approved)
    {
        var result = AdmissionVotePolicy.EvaluateFirstDegreeBallot(participants, white, black);
        Assert.True(result.IsValid);
        Assert.Equal(approved, result.Approved);
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(10, 5, 4)]
    [InlineData(10, 11, -1)]
    public void FirstDegreeBallot_rejects_counts_that_do_not_match_participants(int participants, int white, int black)
        => Assert.False(AdmissionVotePolicy.EvaluateFirstDegreeBallot(participants, white, black).IsValid);
}
