using System.Text.Json;
using AwesomePizza.Controllers;
using AwesomePizza.Database;
using Microsoft.AspNetCore.Mvc;

namespace AwesomePizza.Tests;

public class MenuControllerTests
{
    [Fact]
    public void GetDailyMenu_ReturnsSuccessAndMenuEntries()
    {
        var controller = new MenuController(new InMemoryDatabase());

        var result = controller.GetDailyMenu();

        var okResult = Assert.IsType<OkObjectResult>(result);
        using var response = JsonDocument.Parse(JsonSerializer.Serialize(okResult.Value));
        var root = response.RootElement;
        Assert.True(root.GetProperty("success").GetBoolean());
        Assert.Equal("Daily menu retrieved successfully", root.GetProperty("message").GetString());
        Assert.Equal(5, root.GetProperty("data").GetArrayLength());
    }
}
