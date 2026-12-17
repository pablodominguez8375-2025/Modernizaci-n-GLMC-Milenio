using Xunit;
using PMGM.Api.Modules.Ceremonies;
using PMGM.Api.Modules.GrandSecretariat;

namespace PMGM.Api.Tests.GrandSecretariat;

public sealed class CeremonyReviewDecisionPolicyTests
{
    [Theory]
    [InlineData(CeremonyCodes.Type.WageIncrease)]
    [InlineData(CeremonyCodes.Type.Exaltation)]
    public void SupportsOnlyAdvancementCeremonies(string type)
        => Assert.True(CeremonyReviewDecisionPolicy.IsSupportedCeremony(type));

    [Theory]
    [InlineData(CeremonyCodes.Type.Initiation)]
    [InlineData(CeremonyCodes.Type.Affiliation)]
    [InlineData(CeremonyCodes.Type.Incorporation)]
    public void DoesNotTakeOwnershipOfOtherCeremonyFlows(string type)
        => Assert.False(CeremonyReviewDecisionPolicy.IsSupportedCeremony(type));

    [Theory]
    [InlineData(CeremonyReviewDecisionPolicy.Observe, CeremonyCodes.RequestStatus.Observed)]
    [InlineData(CeremonyReviewDecisionPolicy.RequestAntecedents, CeremonyCodes.RequestStatus.Observed)]
    [InlineData(CeremonyReviewDecisionPolicy.Reject, CeremonyCodes.RequestStatus.Rejected)]
    public void MapsReviewDecisionToStatus(string decision, string expectedStatus)
        => Assert.Equal(expectedStatus, CeremonyReviewDecisionPolicy.ResultingStatus(decision));
}
