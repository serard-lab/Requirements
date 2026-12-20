# The builders that the criteria use, as the specification has them: those of Builder.Specification.cs, which derive
# from Builder's C# classes, and the subclasses of generated builders of Builder.Targets.cs. They override the
# protected hooks of their C# base, which PowerShell can, as public methods: hidden is the nearest that PowerShell has
# to protected.
using module ./Objects.psm1
using module ../Targets/Targets.psd1
using module ../Targets/Targets.Builders.g.psd1
using namespace Builder.PowerShell
using namespace Result.PowerShell
using namespace System.Collections.Concurrent
using namespace System.Threading
using namespace System.Threading.Tasks

# A builder of strings whose hooks a criterion chooses, and which records the calls to them. OnValidate and
# OnInstantiate are script blocks that the hooks run in place of their own work: OnInstantiate takes the arguments of
# Instantiate.
class ProbeBuilder : AbstractBuilder[string] {
    hidden [ConcurrentQueue[string]] $Log = [ConcurrentQueue[string]]::new()
    [scriptblock] $OnValidate
    [scriptblock] $OnInstantiate

    [string[]] Calls() {
        return $this.Log.ToArray()
    }

    [int] Validations() {
        return @($this.Log.ToArray() | Where-Object { $_ -eq 'validate' }).Count
    }

    [int] Instantiations() {
        return @($this.Log.ToArray() | Where-Object { $_ -eq 'instantiate' }).Count
    }

    # A validation that holds one error per message, all about the member Name of the probe.
    static [Task[Result[ValidationResult]]] Invalid([string[]] $messages) {
        $validation = [ValidationResult]::new()
        foreach ($message in $messages) {
            $validation.AddError([MemberName]::new('Name', [ProbeBuilder]), [ArgumentException]::new($message))
        }
        return [Task]::FromResult([Result[ValidationResult]]::Success($validation))
    }

    hidden [Exception] BuildException([Result[ValidationResult]] $validationResult) {
        return [InvalidOperationException]::new('probe')
    }

    hidden [Task[Result[Reference[string]]]] Instantiate([Reference[string]] $reference, [VisitedObjects] $visitedObjects, [CancellationToken] $cancellationToken) {
        $this.Log.Enqueue('instantiate')
        if ($this.OnInstantiate) {
            return & $this.OnInstantiate $reference $visitedObjects $cancellationToken
        }
        # C# awaits a delay here, so that concurrent builds overlap. A hook of PowerShell cannot await: it sleeps.
        Start-Sleep -Milliseconds 20
        return [Task]::FromResult([Result[Reference[string]]]::Success($reference.Resolve('made')))
    }

    hidden [Task[Result[ValidationResult]]] ValidateAsync([CancellationToken] $cancellationToken) {
        $this.Log.Enqueue('validate')
        if ($this.OnValidate) {
            return & $this.OnValidate
        }
        return [Task]::FromResult([Result[ValidationResult]]::Success([ValidationResult]::new()))
    }
}

# A builder of strings in typed mode, which fails with an InvalidOperationException whose message joins its errors.
class TypedProbeBuilder : AbstractBuilder[string, InvalidOperationException] {
    hidden [string[]] $Messages = @()
    [int] $Instantiations

    TypedProbeBuilder() {
    }

    TypedProbeBuilder([string[]] $messages) {
        $this.Messages = $messages
    }

    # The exception of the untyped build, which C# makes protected: a subclass may call it.
    [Exception] UntypedException([Result[ValidationResult]] $validation) {
        return $this.BuildException($validation)
    }

    hidden [InvalidOperationException] TypedBuildException([Result[ValidationResult]] $validationResult) {
        return [InvalidOperationException]::new($validationResult.ValueOrThrow().ToDataAnnotationsValidationResult().ErrorMessage)
    }

    hidden [Task[Result[string, InvalidOperationException]]] InstantiateAsync([CancellationToken] $cancellationToken) {
        $this.Instantiations++
        return [Task]::FromResult([Result[string, InvalidOperationException]]::Success('typed'))
    }

    hidden [Task[Result[Reference[string]]]] Instantiate([Reference[string]] $reference, [VisitedObjects] $visitedObjects, [CancellationToken] $cancellationToken) {
        return [Task]::FromResult([Result[Reference[string]]]::Success($reference.Resolve('untyped')))
    }

    hidden [Task[Result[ValidationResult]]] ValidateAsync([CancellationToken] $cancellationToken) {
        $validation = [ValidationResult]::new()
        foreach ($message in $this.Messages) {
            $validation.AddError([MemberName]::new('Name', [TypedProbeBuilder]), [ArgumentException]::new($message))
        }
        return [Task]::FromResult([Result[ValidationResult]]::Success($validation))
    }
}

# The builder of an item, which counts its instantiations and can be made invalid.
class ItemBuilder : AbstractBuilder[Item] {
    hidden [string] $ItemName
    hidden [bool] $IsInvalid
    [int] $Instantiations

    [ItemBuilder] WithName([string] $value) {
        $this.ItemName = $value
        return $this
    }

    [ItemBuilder] Invalid() {
        $this.IsInvalid = $true
        return $this
    }

    hidden [Exception] BuildException([Result[ValidationResult]] $validationResult) {
        return [InvalidOperationException]::new('item')
    }

    hidden [Task[Result[Reference[Item]]]] Instantiate([Reference[Item]] $reference, [VisitedObjects] $visitedObjects, [CancellationToken] $cancellationToken) {
        $this.Instantiations++
        $made = [Item]::new($(if ($null -eq $this.ItemName) { 'default' } else { $this.ItemName }))
        return [Task]::FromResult([Result[Reference[Item]]]::Success($reference.Resolve($made)))
    }

    hidden [Task[Result[ValidationResult]]] ValidateAsync([CancellationToken] $cancellationToken) {
        $validation = [ValidationResult]::new()
        if ($this.IsInvalid) {
            $validation.AddError([MemberName]::new('Name', [ItemBuilder]), [ArgumentException]::new('invalid item'))
        }
        return [Task]::FromResult([Result[ValidationResult]]::Success($validation))
    }
}

# The builder of a team, which builds its members: each member's builder builds the team again, and meets it in the
# visited objects.
class TeamBuilder : AbstractBuilder[Team] {
    hidden [string] $TeamName
    hidden [string[]] $MemberNames

    TeamBuilder([string] $name, [string[]] $members) {
        $this.TeamName = $name
        $this.MemberNames = $members
    }

    hidden [Exception] BuildException([Result[ValidationResult]] $validationResult) {
        return [InvalidOperationException]::new('team')
    }

    hidden [Task[Result[Reference[Team]]]] Instantiate([Reference[Team]] $reference, [VisitedObjects] $visitedObjects, [CancellationToken] $cancellationToken) {
        $made = [Team]::new($this.TeamName)
        [void] $reference.Resolve($made)
        foreach ($name in $this.MemberNames) {
            $built = [MemberBuilder]::new($name, $this).BuildAsync($visitedObjects, $cancellationToken).GetAwaiter().GetResult()
            if ($built.IsFailure) {
                return [Task]::FromResult([Result[Reference[Team]]]::Failure($built.ValidationResult))
            }
            $made.Members.Add($built.ValueOrThrow().Resolved())
        }
        return [Task]::FromResult([Result[Reference[Team]]]::Success($reference))
    }

    hidden [Task[Result[ValidationResult]]] ValidateAsync([CancellationToken] $cancellationToken) {
        return [Task]::FromResult([Result[ValidationResult]]::Success([ValidationResult]::new()))
    }
}

class MemberBuilder : AbstractBuilder[Member] {
    hidden [string] $MemberName
    hidden [TeamBuilder] $Builder

    MemberBuilder([string] $name, [TeamBuilder] $team) {
        $this.MemberName = $name
        $this.Builder = $team
    }

    hidden [Exception] BuildException([Result[ValidationResult]] $validationResult) {
        return [InvalidOperationException]::new('member')
    }

    hidden [Task[Result[Reference[Member]]]] Instantiate([Reference[Member]] $reference, [VisitedObjects] $visitedObjects, [CancellationToken] $cancellationToken) {
        $made = [Member]::new($this.MemberName)
        [void] $reference.Resolve($made)
        $built = $this.Builder.BuildAsync($visitedObjects, $cancellationToken).GetAwaiter().GetResult()
        if ($built.IsFailure) {
            return [Task]::FromResult([Result[Reference[Member]]]::Failure($built.ValidationResult))
        }
        $made.Team = $built.ValueOrThrow().Resolved()
        return [Task]::FromResult([Result[Reference[Member]]]::Success($reference))
    }

    hidden [Task[Result[ValidationResult]]] ValidateAsync([CancellationToken] $cancellationToken) {
        return [Task]::FromResult([Result[ValidationResult]]::Success([ValidationResult]::new()))
    }
}

# A product builder whose hooks reject a missing name, a negative price and empty tags. PowerShell gives a string
# parameter an empty string for null, so a missing name is an empty one.
class StrictProductBuilder : ProductBuilder {
    hidden [Exception[]] ValidateName([string] $value) {
        if ([string]::IsNullOrEmpty($value)) {
            return [ArgumentException]::new('Name is required.')
        }
        return $null
    }

    hidden [Exception[]] ValidatePrice([Nullable[int]] $value) {
        if ($null -ne $value -and $value -lt 0) {
            return @([ArgumentException]::new('Price is negative.'), [ArgumentException]::new('Prices start at 0.'))
        }
        return $null
    }

    hidden [Exception[]] ValidateTagsItem([string] $item, [int] $index) {
        if ($item.Length -eq 0) {
            return [ArgumentException]::new("Tag $index is empty.")
        }
        return $null
    }
}

# The subclass that makes a label, which its generated builder leaves abstract.
class UpperLabelBuilder : LabelBuilder {
    hidden [Label] CreateInstance() {
        $made = [Label]::new()
        if ($null -ne $this.Text) {
            $made.Text = $this.Text.ToUpperInvariant()
        }
        return $made
    }
}

# The typed instantiation, which Update-Builder leaves to the developer, with a hook that requires an owner.
class StrictAccountBuilder : AccountBuilder {
    hidden [Task[Result[Account, InvalidOperationException]]] InstantiateAsync([CancellationToken] $cancellationToken) {
        return [Task]::FromResult([Result[Account, InvalidOperationException]]::Success($this.CreateInstance()))
    }

    hidden [Exception[]] ValidateOwner([string] $value) {
        if ([string]::IsNullOrEmpty($value)) {
            return [ArgumentException]::new('Owner is required.')
        }
        return $null
    }
}
