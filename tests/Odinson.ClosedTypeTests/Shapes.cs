using System.Text.Json.Serialization;
using Alias = Odinson.ClosedTypeTests.Shape;

namespace Odinson.ClosedTypeTests;

[Json]
[JsonPolymorphic(InferClosedTypePolymorphism = true)]
public closed partial record Shape
{
    public string? Color { get; init; }
}

[Json]
public partial record Circle(int Radius) : Shape;

[Json]
public partial record Square(int Side) : Alias;

// Closed itself, so those below it take its place.
public closed record Solid : Shape;

[Json]
public partial record Cube(int Edge) : Solid;

public static partial class Around
{
    [Json]
    public partial record Ball(int Size) : Solid;
}

[Json]
[JsonPolymorphic(InferClosedTypePolymorphism = true, TypeDiscriminatorPropertyName = "kind", IgnoreUnrecognizedTypeDiscriminators = true)]
public closed partial class Event;

[Json]
public partial class Started : Event
{
    public int At { get; set; }
    public List<Shape>? Shapes { get; set; }
}
