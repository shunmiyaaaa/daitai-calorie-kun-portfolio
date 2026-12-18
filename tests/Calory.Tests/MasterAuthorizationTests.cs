using System.Reflection;
using Calory.Services;
using Microsoft.AspNetCore.Authorization;

namespace Calory.Tests;

public class MasterAuthorizationTests
{
    [Fact]
    public void MasterRole_HasStableName()
    {
        Assert.Equal("Master", MasterRole.Name);
    }

    [Theory]
    [InlineData(typeof(Calory.Pages.Admin.Users.IndexModel))]
    [InlineData(typeof(Calory.Pages.Admin.Users.CreateModel))]
    public void AdminPage_RequiresMasterPolicy(Type pageType)
    {
        var attribute = pageType.GetCustomAttribute<AuthorizeAttribute>();

        Assert.NotNull(attribute);
        Assert.Equal("MasterOnly", attribute.Policy);
    }
}
