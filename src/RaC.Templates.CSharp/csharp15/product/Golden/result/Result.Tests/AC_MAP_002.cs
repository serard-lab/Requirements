using Microsoft.VisualStudio.TestTools.UnitTesting;
using Criterion = Result.Requirements.AC_MAP_002;

namespace Result.Tests;

[TestClass]
public sealed class AC_MAP_002
{
    [TestMethod(DisplayName = Criterion.Id)]
    public void Check() => Assert.Fail(Criterion.Failure);
}
