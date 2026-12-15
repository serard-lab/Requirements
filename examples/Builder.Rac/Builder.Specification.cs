using Builder.CSharp;
using RaC.Sdk;

namespace Builder.Rac;

[Spec("0.1.0", Style.Simple, Assurance.Standard)]
public sealed class BuilderSpecification : Specification
{
    public override Type Subject => typeof(DocumentBuilder);
    public override IReadOnlyList<Operation> Operations =>
    [
        Operation.Bind((DocumentBuilder b, string title) => b.SetTitle(title)).For<FEAT_BUILD>(),
        Operation.Bind((DocumentBuilder b, string section) => b.AddSection(section)).For<FEAT_BUILD>(),
        Operation.Bind((DocumentBuilder b) => b.Build()).For<FEAT_BUILD>()
    ];
}

public sealed class FEAT_BUILD : Feature,
    ISatisfies<REQ_001_Require_A_Title_And_Preserve_Section_Order>,
    ISatisfies<REQ_002_Keep_Built_Documents_Independent>
{
    public override string Title => "Build a document step by step";
}

[Id(typeof(AC_BUILD_001_Require_A_Title))]
public sealed class MissingTitle : Scenario<FEAT_BUILD>,
    IVerifies<REQ_001_Require_A_Title_And_Preserve_Section_Order>
{
    public override void Verify(ExecutionScope scope)
    {
        var b = new DocumentBuilder();
        var missing = b.Build();
        Expect(!missing.IsOk && missing.Error == BuildError.MissingTitle);
        b.SetTitle("Guide");
        var ready = b.Build();
        Expect(ready.IsOk && ready.Value.Title == "Guide" && ready.Value.Sections.Count == 0);
    }
}

[Id(typeof(AC_BUILD_002_Keep_Earlier_Documents_Intact))]
public sealed class IndependentBuilds : Scenario<FEAT_BUILD>,
    IVerifies<REQ_002_Keep_Built_Documents_Independent>,
    IVerifies<REQ_001_Require_A_Title_And_Preserve_Section_Order>
{
    public override void Verify(ExecutionScope scope)
    {
        var b = new DocumentBuilder();
        b.SetTitle("Guide").AddSection("Introduction");
        var first = b.Build();
        b.AddSection("Examples");
        var second = b.Build();
        Expect(second.IsOk && second.Value.Title == "Guide" &&
            second.Value.Sections.SequenceEqual(["Introduction", "Examples"]));
        Expect(first.IsOk && first.Value.Title == "Guide" && first.Value.Sections.SequenceEqual(["Introduction"]));
    }
}

[Id(typeof(AC_BUILD_003_Match_Builder_State))]
public sealed class StateAfterEveryStep : Invariant<FEAT_BUILD>,
    IVerifies<REQ_001_Require_A_Title_And_Preserve_Section_Order>
{
    public override void Verify(ExecutionScope scope)
    {
        // Explore every history up to four steps over a small, deterministic input alphabet.
        for (var length = 0; length <= 4; length++)
        for (var history = 0; history < (1 << (2 * length)); history++)
        {
            var builder = new DocumentBuilder();
            string? title = null;
            var sections = new List<string>();
            Observe();
            for (var step = 0; step < length; step++)
            {
                var action = (history >> (2 * step)) & 3;
                var text = action % 2 == 0 ? "A" : "B";
                if (action < 2)
                {
                    title = text;
                    builder.SetTitle(text);
                }
                else
                {
                    sections.Add(text);
                    builder.AddSection(text);
                }
                Observe();
            }

            void Observe()
            {
                var result = builder.Build();
                Expect(result.IsOk == (title != null));
                if (result.IsOk)
                    Expect(result.Value.Title == title && result.Value.Sections.SequenceEqual(sections));
                else
                    Expect(result.Error == BuildError.MissingTitle);
                Expect(builder.Title == title && builder.Sections.SequenceEqual(sections));
            }
        }
    }
}
