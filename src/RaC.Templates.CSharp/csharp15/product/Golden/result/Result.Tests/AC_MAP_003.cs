using Microsoft.VisualStudio.TestTools.UnitTesting;
using Criterion = Result.Requirements.AC_MAP_003;

namespace Result.Tests;

[TestClass]
public sealed class AC_MAP_003
{
    [TestMethod(DisplayName = Criterion.Id)]
    public void Check() => Assert.Fail(Criterion.Failure);
}
