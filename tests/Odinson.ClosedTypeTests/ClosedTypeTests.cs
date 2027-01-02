using System.Text.Json;
using Odinson.Documents;

namespace Odinson.ClosedTypeTests;

// The derived types of a closed class are found without a list. System.Text.Json says what is right.
public sealed class ClosedTypeTests
{
    [Fact]
    public void EachDerivedTypeIsWrittenAndReadByItsName()
    {
        foreach (Shape shape in (Shape[])[new Circle(1) { Color = "red" }, new Square(2), new Cube(3), new Around.Ball(4)])
        {
            string json = JsonSerializer.Serialize(shape);
            Assert.Equal(json, shape.ToJson());
            Assert.Equal(shape, Shape.FromJson(json));
        }
    }

    [Fact]
    public void TheOtherSettingsCountToo()
    {
        Event started = new Started { At = 5, Shapes = [new Circle(1), new Cube(2)] };
        string json = JsonSerializer.Serialize(started);

        Assert.Equal(json, started.ToJson());
        Assert.Equal("""{"kind":"Started","At":5,"Shapes":[{"$type":"Circle","Radius":1,"Color":null},{"$type":"Cube","Edge":2,"Color":null}]}""", json);
        Assert.Equal(json, Event.FromJson(json)!.ToJson());
    }

    [Theory]
    [InlineData("""{"$type":"Solid"}""")]
    [InlineData("""{"$type":"Shape"}""")]
    [InlineData("""{"$type":"circle","Radius":1}""")]
    [InlineData("""{"Radius":1}""")]
    public void OtherNamesAreErrors(string json)
    {
        Assert.ThrowsAny<Exception>(() => JsonSerializer.Deserialize<Shape>(json));
        Assert.Throws<JsonException>(() => Shape.FromJson(json));
    }
}
