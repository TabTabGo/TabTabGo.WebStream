using TabTabGo.WebStream.Model;

namespace TabTabGo.WebStream.Tests.Model;

public class UserIdDataTests
{
    [Fact]
    public void From_SetsUserAndTenant()
    {
        var data = UserIdData.From("u1", "t1");

        Assert.Equal("u1", data.UserId);
        Assert.Equal("t1", data.TenantId);
    }

    [Fact]
    public void UserIdData_EqualByValue()
    {
        var a = UserIdData.From("u1", "t1");
        var b = UserIdData.From("u1", "t1");

        Assert.True(a.Equals(b));
        Assert.True(a.Equals((object)b));
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.Single(new[] { a, b }.Distinct());
    }

    [Fact]
    public void UserIdData_Equality_IsOrdinalAndCaseSensitive()
    {
        Assert.False(UserIdData.From("u1", "t1").Equals(UserIdData.From("U1", "t1")));
        Assert.False(UserIdData.From("u1", "t1").Equals(UserIdData.From("u1", "T1")));
        Assert.False(UserIdData.From("u1", "t1").Equals(UserIdData.From("u1", "t2")));
    }

    [Fact]
    public void UserIdData_NotEqualToNullOrOtherType()
    {
        var data = UserIdData.From("u1", "t1");

        Assert.False(data.Equals((UserIdData?)null));
        Assert.False(data.Equals("u1"));
    }

    [Fact]
    public void UserIdData_NullTenant_NormalisedToEmpty()
    {
        // justified: a hub identity can carry no tenant; the null reaches From from a nullable claim
        var viaFrom = UserIdData.From("u1", null!);
        var viaSetter = new UserIdData { UserId = "u1", TenantId = null! };

        Assert.Equal(string.Empty, viaFrom.TenantId);
        Assert.Equal(string.Empty, viaSetter.TenantId);
        Assert.True(viaFrom.Equals(UserIdData.From("u1", string.Empty)));
    }

    [Fact]
    public void ToString_ContainsTenantAndUser()
    {
        var text = UserIdData.From("u1", "t1").ToString();

        Assert.Contains("u1", text);
        Assert.Contains("t1", text);
    }
}
