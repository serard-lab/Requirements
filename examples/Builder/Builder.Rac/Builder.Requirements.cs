using RaC.Sdk;

namespace Builder.Rac;

// ---- Requirements ----

public sealed class REQ_001_Build_Each_Object_Once : FunctionalRequirement
{
    public override string Statement => "A builder makes its object once, and every later or concurrent build returns the same reference.";

    public override Intent Intent => new(
        Why: "Callers share builders between tasks and must all get the same object.",
        When: "A builder is built once or many times, at once or in turn",
        Where: "AbstractBuilder.BuildAsync and Reference",
        How: "Count the instantiations and compare the references that the builds return.");
}

public sealed class REQ_002_Validate_Before_Building : FunctionalRequirement
{
    public override string Statement => "A builder validates its input first, and makes nothing when validation fails.";

    public override Intent Intent => new(
        Why: "Callers must never get an object made from invalid input.",
        When: "A builder with invalid input is built",
        Where: "AbstractBuilder.BuildAsync and its ValidateAsync",
        How: "Check the failure, its messages and members, and that nothing was instantiated.");
}

public sealed class REQ_003_Build_Object_Graphs : FunctionalRequirement
{
    public override string Statement => "Builders that build each other share the visited objects, so a cycle ends and back references point at the same object.";

    public override Intent Intent => new(
        Why: "Callers build graphs whose objects refer to each other.",
        When: "A builder builds another one, which builds the first",
        Where: "VisitedObjects and AbstractBuilder.BuildAsync",
        How: "Build cycles and parents with children, and compare the objects.");
}

public sealed class REQ_004_Resolve_References_Once : FunctionalRequirement
{
    public override string Statement => "A reference is resolved once to a value, and reading it before then fails loudly.";

    public override Intent Intent => new(
        Why: "Objects of a graph refer to each other before every one of them is made.",
        When: "A reference is made, resolved and read",
        Where: "Reference",
        How: "Read before and after resolving, and resolve twice, with null, and from many threads.");
}

public sealed class REQ_005_Collect_Errors_By_Member : FunctionalRequirement
{
    public override string Statement => "A validation collects the exceptions of each member and turns them into one validation error.";

    public override Intent Intent => new(
        Why: "Callers must see every invalid member at once.",
        When: "Errors are added to a validation",
        Where: "ValidationResult",
        How: "Add errors in each way, from many threads, and compare the validation error.");
}

public sealed class REQ_006_Report_Typed_Failures : FunctionalRequirement
{
    public override string Statement => "A typed builder reports a failed validation with an exception of the type it declares.";

    public override Intent Intent => new(
        Why: "Callers handle build failures as their own exception type.",
        When: "A typed builder is built",
        Where: "AbstractResultBuilder.BuildAsync",
        How: "Check the typed failure and the success.");
}

public sealed class REQ_007_Hold_References_In_Lists : FunctionalRequirement
{
    public override string Statement => "A list of references gives only the resolved values, and a list of builders gives their references.";

    public override Intent Intent => new(
        Why: "Collections of a graph hold objects that are not made yet.",
        When: "A list holds references or builders",
        Where: "ReferenceList and BuilderList",
        How: "Mix resolved and unresolved references, and compare what each method gives.");
}

public sealed class REQ_008_Compose_Collections : FunctionalRequirement
{
    public override string Statement => "List and dictionary builders take values and builders, and build the builders with the visited objects of their parent.";

    public override Intent Intent => new(
        Why: "Builders of collections must build their items inside the graph of their parent.",
        When: "A list or dictionary builder is built",
        Where: "ListBuilder, DictionaryBuilder and NestedDictionaryBuilder",
        How: "Compare the built collections, their order, overrides and shared builders.");
}

public sealed class REQ_009_Generate_Builders : FunctionalRequirement
{
    public override string Statement => "A class marked as a builder gets a builder with a With method per property, a Validate hook per property, and the instantiation that it chose.";

    public override Intent Intent => new(
        Why: "Callers must not write builders by hand.",
        When: "A class has the Builder attribute",
        Where: "The builder generator and the classes that it writes",
        How: "Build marked classes with each overload, hook and instantiation.");
}

// ---- Acceptance criteria ----

public sealed record AC_BUILD_001_Instantiate_After_Validation() : AcceptanceId(
    Why: "Make the object",
    When: "A valid builder is built",
    Where: "AbstractBuilder.BuildAsync",
    How: "Check the order of the hooks, and that the reference is resolved to the made object.");

public sealed record AC_BUILD_002_Build_Once_Concurrently() : AcceptanceId(
    Why: "Share one object between tasks",
    When: "Twenty tasks build one builder at once",
    Where: "AbstractBuilder.BuildAsync",
    How: "Count the instantiations and compare the references.");

public sealed record AC_BUILD_003_Return_The_Built_Reference() : AcceptanceId(
    Why: "Build again for free",
    When: "A built builder is built again",
    Where: "AbstractBuilder.BuildAsync and Reference",
    How: "Compare the references, and count the validations and instantiations.");

public sealed record AC_BUILD_004_Adopt_A_Resolved_Reference() : AcceptanceId(
    Why: "Let instantiation return another reference",
    When: "Instantiate returns a resolved reference of its own",
    Where: "AbstractBuilder.BuildAsync",
    How: "Check that the builder's reference takes its value.");

public sealed record AC_BUILD_005_Reject_An_Unresolved_Reference() : AcceptanceId(
    Why: "Never return an object that was not made",
    When: "Instantiate returns an unresolved reference of its own",
    Where: "AbstractBuilder.BuildAsync",
    How: "Compare the message of the failure.");

public sealed record AC_BUILD_006_Pass_Instantiation_Failures_On() : AcceptanceId(
    Why: "Report why the object was not made",
    When: "Instantiate returns a failure",
    Where: "AbstractBuilder.BuildAsync",
    How: "Compare the failure, and check that the reference stays unresolved.");

public sealed record AC_BUILD_007_Stop_When_Cancelled() : AcceptanceId(
    Why: "Let callers give up",
    When: "A builder is built with a cancelled token",
    Where: "AbstractBuilder.BuildAsync",
    How: "Check the cancellation before a build, and the reference after one.");

public sealed record AC_VALID_001_Fail_Without_Instantiating() : AcceptanceId(
    Why: "Make nothing from invalid input",
    When: "The validation of a builder holds errors",
    Where: "AbstractBuilder.BuildAsync",
    How: "Compare the message and members of the failure, and count the instantiations.");

public sealed record AC_VALID_002_Pass_Validation_Failures_On() : AcceptanceId(
    Why: "Report a validation that could not run",
    When: "ValidateAsync returns a failure",
    Where: "AbstractBuilder.BuildAsync",
    How: "Compare the failure and count the instantiations.");

public sealed record AC_VALID_003_Validate_Again_After_A_Failure() : AcceptanceId(
    Why: "Let callers fix the input and build again",
    When: "A builder whose validation failed is built again",
    Where: "AbstractBuilder.BuildAsync",
    How: "Fail once, then succeed, and count the validations.");

public sealed record AC_GRAPH_001_Stop_At_Visited_Builders() : AcceptanceId(
    Why: "End cycles",
    When: "A builder builds itself while it instantiates",
    Where: "AbstractBuilder.BuildAsync and VisitedObjects",
    How: "Check that the nested build returns the same unresolved reference, and count the instantiations.");

public sealed record AC_GRAPH_002_Link_Back_References() : AcceptanceId(
    Why: "Build parents and children that refer to each other",
    When: "A parent builds its children, which build their parent",
    Where: "AbstractBuilder.BuildAsync and VisitedObjects",
    How: "Compare the children's parent with the built parent.");

public sealed record AC_GRAPH_003_Track_Objects_By_Identity() : AcceptanceId(
    Why: "Tell equal objects apart",
    When: "Objects are visited",
    Where: "VisitedObjects.IsVisited",
    How: "Visit null, an object twice, and two equal objects.");

public sealed record AC_REF_001_Start_Unresolved() : AcceptanceId(
    Why: "Refer to an object that is not made yet",
    When: "An unresolved reference is read",
    Where: "Reference",
    How: "Check IsResolved, TryResolved and the exception of Resolved.");

public sealed record AC_REF_002_Resolve_Once() : AcceptanceId(
    Why: "Keep a reference to one object",
    When: "A reference is resolved once, twice or with null",
    Where: "Reference.Resolve",
    How: "Compare the value and the exceptions.");

public sealed record AC_REF_003_Start_Resolved() : AcceptanceId(
    Why: "Refer to an object that exists",
    When: "A reference is made with its value",
    Where: "Reference",
    How: "Compare the value from each way of making it.");

public sealed record AC_REF_004_Resolve_Concurrently() : AcceptanceId(
    Why: "Share references between threads",
    When: "Many threads resolve one reference at once",
    Where: "Reference.Resolve",
    How: "Check that exactly one wins and that every read gives its value.");

public sealed record AC_ERRORS_001_Start_Without_Errors() : AcceptanceId(
    Why: "Tell a valid input",
    When: "A validation has no errors",
    Where: "ValidationResult",
    How: "Check IsSuccess and the validation error it gives.");

public sealed record AC_ERRORS_002_Collect_Errors_By_Member() : AcceptanceId(
    Why: "Report every invalid member",
    When: "Errors are added one by one, by member or in pairs",
    Where: "ValidationResult",
    How: "Compare the message and members of the validation error.");

public sealed record AC_ERRORS_003_Reject_Missing_Errors() : AcceptanceId(
    Why: "Fail loudly on a missing error",
    When: "A null exception or list is added",
    Where: "ValidationResult",
    How: "Check the exceptions.");

public sealed record AC_ERRORS_004_Keep_Members_Without_Messages() : AcceptanceId(
    Why: "Report a member even with no exception",
    When: "An empty list of errors is added for a member",
    Where: "ValidationResult",
    How: "Check IsSuccess, the default message and the member.");

public sealed record AC_ERRORS_005_Collect_Concurrently() : AcceptanceId(
    Why: "Validate members in parallel",
    When: "Many threads add errors at once",
    Where: "ValidationResult",
    How: "Compare the messages and members of the validation error.");

public sealed record AC_TYPED_001_Fail_With_The_Typed_Exception() : AcceptanceId(
    Why: "Handle failures as the declared exception",
    When: "The validation of a typed builder holds errors",
    Where: "AbstractResultBuilder.BuildAsync",
    How: "Compare the error and count the instantiations.");

public sealed record AC_TYPED_002_Instantiate_After_Validation() : AcceptanceId(
    Why: "Make the object",
    When: "A valid typed builder is built",
    Where: "AbstractResultBuilder.BuildAsync",
    How: "Compare the value of the success.");

public sealed record AC_TYPED_003_Share_The_Exception_Factory() : AcceptanceId(
    Why: "Make the same exception in both modes",
    When: "The untyped exception of a typed builder is asked for",
    Where: "AbstractResultBuilder.BuildException",
    How: "Compare it with the typed exception.");

public sealed record AC_REFLIST_001_Read_Resolved_Items() : AcceptanceId(
    Why: "Read only the objects that exist",
    When: "A list of resolved and unresolved references is read",
    Where: "ReferenceList enumeration, Queryable, CopyTo, ElementAt and the indexer",
    How: "Compare the values, the count, and the exceptions of unresolved items.");

public sealed record AC_REFLIST_002_Query_Resolved_Items() : AcceptanceId(
    Why: "Query the objects that exist",
    When: "A list of resolved and unresolved references is queried",
    Where: "ReferenceList Any, All, Where, Select, Contains and IndexOf",
    How: "Compare each answer, empty lists included.");

public sealed record AC_REFLIST_003_Change_Items() : AcceptanceId(
    Why: "Use the list as a list",
    When: "Items are added, inserted, replaced and removed",
    Where: "ReferenceList",
    How: "Compare the items after each change.");

public sealed record AC_BUILDERLIST_001_Add_Configured_Builders() : AcceptanceId(
    Why: "Configure builders in place",
    When: "New is called",
    Where: "BuilderList.New",
    How: "Check the returned list, the added builder and its configuration.");

public sealed record AC_BUILDERLIST_002_List_The_References() : AcceptanceId(
    Why: "Refer to objects before they are built",
    When: "The references of a list of builders are asked for",
    Where: "BuilderList.AsReferenceList",
    How: "Compare them with the builders' references, before and after the builds.");

public sealed record AC_DICT_001_Collect_Entries() : AcceptanceId(
    Why: "Build a dictionary fluently",
    When: "Entries are added",
    Where: "DictionaryBuilder",
    How: "Compare the dictionary, overwritten keys included, and check the fluent returns.");

public sealed record AC_DICT_002_Build_Nested_Values() : AcceptanceId(
    Why: "Build the values of a dictionary",
    When: "Values, builders and configurations are added",
    Where: "NestedDictionaryBuilder",
    How: "Compare the dictionary, and check that the last entry of a key wins.");

public sealed record AC_DICT_003_Build_Shared_Builders_Once() : AcceptanceId(
    Why: "Keep one object per builder",
    When: "One builder is the value of two keys",
    Where: "NestedDictionaryBuilder.BuildAsync",
    How: "Compare both values and count the instantiations.");

public sealed record AC_DICT_004_Fail_With_A_Value() : AcceptanceId(
    Why: "Fail loudly when a value cannot be built",
    When: "A value builder fails",
    Where: "NestedDictionaryBuilder.BuildAsync",
    How: "Check the exception.");

public sealed record AC_LISTBUILDER_001_Put_Values_Before_Built_Items() : AcceptanceId(
    Why: "Know the order of the items",
    When: "Values, builders and configurations are added in any order",
    Where: "ListBuilder",
    How: "Compare the built list, and check the fluent returns.");

public sealed record AC_LISTBUILDER_002_Build_Shared_Builders_Once() : AcceptanceId(
    Why: "Keep one object per builder",
    When: "One builder is added twice",
    Where: "ListBuilder.BuildAsync",
    How: "Compare both items and count the instantiations.");

public sealed record AC_LISTBUILDER_003_Fail_With_An_Item() : AcceptanceId(
    Why: "Fail loudly when an item cannot be built",
    When: "An item builder fails",
    Where: "ListBuilder.BuildAsync",
    How: "Check the exception.");

public sealed record AC_GEN_001_Set_Properties() : AcceptanceId(
    Why: "Set each property fluently",
    When: "With methods are called",
    Where: "A generated builder that instantiates with an initializer",
    How: "Compare the built object, and check the fluent returns.");

public sealed record AC_GEN_002_Accumulate_Items() : AcceptanceId(
    Why: "Add items one by one",
    When: "The singular With methods of a list or a dictionary are called",
    Where: "A generated builder",
    How: "Compare the built collections, and check that a whole collection is kept as given.");

public sealed record AC_GEN_003_Build_Nested_Items() : AcceptanceId(
    Why: "Build items with their own generated builders",
    When: "A list or dictionary holds a class marked as a builder",
    Where: "A generated builder",
    How: "Compare the built items, by value, configuration and bulk configuration.");

public sealed record AC_GEN_004_Validate_Properties() : AcceptanceId(
    Why: "Reject invalid properties",
    When: "A Validate hook returns errors",
    Where: "A generated builder",
    How: "Compare the message and members of the failure.");

public sealed record AC_GEN_005_Validate_Items() : AcceptanceId(
    Why: "Reject invalid items",
    When: "An item Validate hook returns errors",
    Where: "A generated builder",
    How: "Compare the members of the failure, with the index of each item.");

public sealed record AC_GEN_006_Instantiate_With_A_Constructor() : AcceptanceId(
    Why: "Build classes without setters",
    When: "A class asks for its constructor",
    Where: "A generated builder",
    How: "Compare the built object.");

public sealed record AC_GEN_007_Instantiate_With_A_Factory() : AcceptanceId(
    Why: "Build classes made by a factory",
    When: "A class names its factory",
    Where: "A generated builder",
    How: "Compare the built object.");

public sealed record AC_GEN_008_Instantiate_Custom() : AcceptanceId(
    Why: "Let the developer make the object",
    When: "A class asks for a custom instantiation",
    Where: "A generated builder and its subclass",
    How: "Compare the built object.");

public sealed record AC_GEN_009_Fail_With_The_Declared_Exception() : AcceptanceId(
    Why: "Build marked classes in typed mode",
    When: "A class declares the exception of its builder",
    Where: "A generated typed builder",
    How: "Compare the error of the failure and the value of the success.");
