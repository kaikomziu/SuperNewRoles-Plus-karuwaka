using System;
using System.Linq;
using System.Reflection;
using SuperNewRoles.Modules;
using SuperNewRoles.Roles;
using Xunit;

namespace SuperNewRoles.Tests;

public class SHROptionRegistrationTests
{
    [Fact]
    public void OptionFieldsHaveGloballyUniqueNamesBeforeMenuInitialization()
    {
        var duplicates = typeof(RoleId).Assembly.GetTypes()
            .SelectMany(type => type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
            .Where(field => field.FieldType == typeof(CustomOptionCategory)
                || Attribute.IsDefined(field, typeof(CustomOptionBaseAttribute)))
            .GroupBy(field => field.Name)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key + ": " + string.Join(", ", group.Select(field => field.DeclaringType?.FullName)))
            .ToArray();
        Assert.True(duplicates.Length == 0, string.Join(Environment.NewLine, duplicates));
    }
}
