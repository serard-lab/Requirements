#requires -Version 7.0
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# Invoke-RacDesign, Get-RacCli, Build-GeneratedWorkspace and Get-SourceDigest.
Import-Module ([IO.Path]::Combine($PSScriptRoot, 'Test-DesignGeneration.psm1')) -ErrorAction Stop

function Edit-TextOnce {
    <#
    .SYNOPSIS
    Replaces a text that must be in a file exactly once, and keeps the line ends of the file.
    #>
    [CmdletBinding(SupportsShouldProcess)]
    param(
        [Parameter(Mandatory)][string]$Path,
        [Parameter(Mandatory)][string]$Old,
        [Parameter(Mandatory)][string]$New
    )
    $text = [IO.File]::ReadAllText($Path)
    $at = $text.IndexOf($Old, [StringComparison]::Ordinal)
    if ($at -lt 0 -or $text.IndexOf($Old, $at + 1, [StringComparison]::Ordinal) -ge 0) { throw "'$Old' is not exactly once in $Path." }
    if ($PSCmdlet.ShouldProcess($Path, "Replace '$Old'")) {
        [IO.File]::WriteAllText($Path, $text.Substring(0, $at) + $New + $text.Substring($at + $Old.Length), [Text.UTF8Encoding]::new($false))
    }
}

# What a developer changes in the code of a plan and of Contracts, by language, as Old and New of Edit-TextOnce. Each
# language has a private change, a public change that the design cannot read one way only, a field of a shared message
# that changes its type, and a public operation. Subjects are those of the ambiguous finding, the operation and the field.
# Reverse holds the changes of RequestPayment that the other reverse rules take back, in the order of $script:reverse,
# then a new value of the plan: a copy of RequestPayment named PaymentNote, which the plan exports. A change with From
# makes a new file of another one, with Replace in order; one with Append adds to the end of a file.
$script:edits = @{
    php = @{
        Plan       = 'Payments'
        # The other plan that uses Contracts, which the change of the field must name.
        Other      = 'Orders'
        Ambiguity  = 'A method that may be a property'
        Private    = @{ Path = 'Payments.PHP/packages/payments/src/PaymentAdapter.php'; Old = '    // The state goes here.'
            New = "    /** @var array<string, int> */`n    private array `$attempts = [];`n`n    private function remember(string `$orderId, int `$attempt): void`n    {`n        `$this->attempts[`$orderId] = `$attempt;`n    }" }
        Ambiguous  = @{ Path = 'Payments.PHP/packages/payments/src/PaymentAdapter.php'; Old = '    public function processPayment('
            New = "    public function pending(): int`n    {`n        return count(`$this->attempts);`n    }`n`n    public function processPayment(" }
        Field      = @{ Path = 'Contracts.PHP/packages/contracts/src/RequestPayment.php'; Old = 'public int $attempt'; New = 'public string $attempt' }
        Operation  = @{ Path = 'Payments.PHP/packages/payments/src/PaymentAdapter.php'; Old = '    public function processPayment('
            New = "    public function refund(RequestPayment `$request): void`n    {`n        throw new \LogicException('Not yet implemented');`n    }`n`n    public function processPayment(" }
        Subjects   = 'PaymentAdapter.Pending', 'PaymentAdapter.Refund', 'RequestPayment.Attempt'
        Reverse    = @(
            @{ Name = 'A new optional field'; Changes = @(@{ Path = 'Contracts.PHP/packages/contracts/src/RequestPayment.php'; Old = 'public int $attempt'; New = 'public int $attempt, public ?string $currency' }) }
            @{ Name = 'An optional value'; Changes = @(@{ Path = 'Contracts.PHP/packages/contracts/src/RequestPayment.php'; Old = 'public int $attempt'; New = 'public ?int $attempt' }) }
            @{ Name = 'A list'; Changes = @(@{ Path = 'Contracts.PHP/packages/contracts/src/RequestPayment.php'; Old = '    public function __construct('
                        New = "    /**`n     * @param list<int> `$attempt`n     */`n    public function __construct(" }, @{ Path = 'Contracts.PHP/packages/contracts/src/RequestPayment.php'; Old = 'public int $attempt'; New = 'public array $attempt' }) }
            @{ Name = 'A decided rename'; Changes = @(@{ Path = 'Contracts.PHP/packages/contracts/src/RequestPayment.php'; Old = 'public int $attempt'; New = 'public int $tries' }) }
            @{ Name = 'A new value of the plan'; Changes = @(@{ Path = 'Payments.PHP/packages/payments/src/PaymentNote.php'; From = 'Contracts.PHP/packages/contracts/src/RequestPayment.php'
                        Replace = [ordered]@{ 'RequestPayment' = 'PaymentNote'; 'namespace Contracts;' = 'namespace Payments;' } }) }
        )
        Output     = '.rac/inspect/php-declarations.json'
    }
    rust = @{
        Plan       = 'Orders'
        Other      = 'Payments'
        Ambiguity  = 'A field that is gone while another is new'
        Private    = @{ Path = 'Orders.Rust/crates/orders/src/order_coordinator.rs'; Old = "impl OrderCoordinator {`n"
            New = "impl OrderCoordinator {`n    fn remember(&mut self, order_id: &str) {`n        let _ = order_id;`n    }`n`n" }
        Ambiguous  = @{ Path = 'Contracts.Rust/crates/contracts/src/request_payment.rs'; Old = 'pub order_id: String'; New = 'pub order_ref: String' }
        Field      = @{ Path = 'Contracts.Rust/crates/contracts/src/request_payment.rs'; Old = 'pub attempt: i32'; New = 'pub attempt: String' }
        Operation  = @{ Path = 'Orders.Rust/crates/orders/src/order_coordinator.rs'; Old = "    /// SAGA:OP-HANDLE`n"
            New = "    pub fn cancel(&mut self, order_id: &str) {`n        let _ = order_id;`n        todo!()`n    }`n`n    /// SAGA:OP-HANDLE`n" }
        Subjects   = 'RequestPayment.OrderRef', 'OrderCoordinator.Cancel', 'RequestPayment.Attempt'
        Reverse    = @(
            @{ Name = 'A new optional field'; Changes = @(@{ Path = 'Contracts.Rust/crates/contracts/src/request_payment.rs'; Old = "    pub attempt: i32,`n"; New = "    pub attempt: i32,`n    pub currency: Option<String>,`n" }) }
            @{ Name = 'An optional value'; Changes = @(@{ Path = 'Contracts.Rust/crates/contracts/src/request_payment.rs'; Old = 'pub attempt: i32'; New = 'pub attempt: Option<i32>' }) }
            @{ Name = 'A list'; Changes = @(@{ Path = 'Contracts.Rust/crates/contracts/src/request_payment.rs'; Old = 'pub attempt: i32'; New = 'pub attempt: Vec<i32>' }) }
            @{ Name = 'A decided rename'; Changes = @(@{ Path = 'Contracts.Rust/crates/contracts/src/request_payment.rs'; Old = 'pub attempt: i32'; New = 'pub tries: i32' }) }
            @{ Name = 'A new value of the plan'; Changes = @(@{ Path = 'Orders.Rust/crates/orders/src/payment_note.rs'; From = 'Contracts.Rust/crates/contracts/src/request_payment.rs'; Replace = [ordered]@{ 'RequestPayment' = 'PaymentNote' } }
                    @{ Path = 'Orders.Rust/crates/orders/src/lib.rs'; Append = "mod payment_note;`npub use payment_note::PaymentNote;`n" }) }
        )
        Output     = '.rac/inspect/rust-declarations.json'
    }
    powershell = @{
        Plan       = 'Payments'
        Other      = 'Orders'
        Ambiguity  = 'A field of the C# of a module that is gone while another is new'
        Private    = @{ Path = 'Payments.PowerShell/modules/Payments/Payments.psm1'; Old = "class PaymentAdapter : PaymentPortInput {`n"
            New = "class PaymentAdapter : PaymentPortInput {`n    hidden [int] `$attempts = 0`n`n    hidden [void] Remember([int] `$attempt) {`n        `$this.attempts = `$attempt`n    }`n`n" }
        Ambiguous  = @{ Path = 'Contracts.PowerShell/modules/Contracts/Types/RequestPayment.cs'; Old = 'string OrderId'; New = 'string OrderRef' }
        Field      = @{ Path = 'Contracts.PowerShell/modules/Contracts/Types/RequestPayment.cs'; Old = 'int Attempt'; New = 'string Attempt' }
        Operation  = @{ Path = 'Payments.PowerShell/modules/Payments/Payments.psm1'; Old = '    [void] ProcessPayment('
            New = "    [void] Refund([Contracts.PowerShell.RequestPayment] `$request) {`n        throw [System.NotImplementedException]::new()`n    }`n`n    [void] ProcessPayment(" }
        Subjects   = 'RequestPayment.OrderRef', 'PaymentAdapter.Refund', 'RequestPayment.Attempt'
        Reverse    = @(
            @{ Name = 'A new optional field'; Changes = @(@{ Path = 'Contracts.PowerShell/modules/Contracts/Types/RequestPayment.cs'; Old = 'int Attempt'; New = 'int Attempt, string? Currency' }) }
            @{ Name = 'An optional value'; Changes = @(@{ Path = 'Contracts.PowerShell/modules/Contracts/Types/RequestPayment.cs'; Old = 'int Attempt'; New = 'int? Attempt' }) }
            @{ Name = 'A list'; Changes = @(@{ Path = 'Contracts.PowerShell/modules/Contracts/Types/RequestPayment.cs'; Old = 'int Attempt'; New = 'IReadOnlyList<int> Attempt' }) }
            @{ Name = 'A decided rename'; Changes = @(@{ Path = 'Contracts.PowerShell/modules/Contracts/Types/RequestPayment.cs'; Old = 'int Attempt'; New = 'int Tries' }) }
            @{ Name = 'A new value of the plan'; Changes = @(@{ Path = 'Payments.PowerShell/modules/Payments/Types/PaymentNote.cs'; From = 'Contracts.PowerShell/modules/Contracts/Types/RequestPayment.cs'
                        Replace = [ordered]@{ 'RequestPayment' = 'PaymentNote'; 'namespace Contracts.PowerShell' = 'namespace Payments.PowerShell' } }) }
        )
        Output     = '.rac/inspect/powershell-declarations.json'
    }
    python = @{
        Plan       = 'Payments'
        Other      = 'Orders'
        Ambiguity  = 'A field that is gone while another is new'
        Private    = @{ Path = 'Payments.Python/packages/payments/src/payments/payment_adapter.py'; Old = '    # The state goes here.'
            New = "    _attempts: int = 0`n`n    def _remember(self, attempt: int) -> None:`n        self._attempts = attempt" }
        Ambiguous  = @{ Path = 'Contracts.Python/packages/contracts/src/contracts/request_payment.py'; Old = '    order_id: str'; New = '    order_ref: str' }
        Field      = @{ Path = 'Contracts.Python/packages/contracts/src/contracts/request_payment.py'; Old = '    attempt: int'; New = '    attempt: str' }
        Operation  = @{ Path = 'Payments.Python/packages/payments/src/payments/payment_adapter.py'; Old = '    def process_payment('
            New = "    def refund(self, request: RequestPayment) -> None:`n        raise NotImplementedError`n`n    def process_payment(" }
        Subjects   = 'RequestPayment.OrderRef', 'PaymentAdapter.Refund', 'RequestPayment.Attempt'
        Reverse    = @(
            @{ Name = 'A new optional field'; Changes = @(@{ Path = 'Contracts.Python/packages/contracts/src/contracts/request_payment.py'; Old = "    attempt: int`n"; New = "    attempt: int`n    currency: str | None`n" }) }
            @{ Name = 'An optional value'; Changes = @(@{ Path = 'Contracts.Python/packages/contracts/src/contracts/request_payment.py'; Old = "    attempt: int`n"; New = "    attempt: int | None`n" }) }
            @{ Name = 'A list'; Changes = @(@{ Path = 'Contracts.Python/packages/contracts/src/contracts/request_payment.py'; Old = "    attempt: int`n"; New = "    attempt: tuple[int, ...]`n" }) }
            @{ Name = 'A decided rename'; Changes = @(@{ Path = 'Contracts.Python/packages/contracts/src/contracts/request_payment.py'; Old = "    attempt: int`n"; New = "    tries: int`n" }) }
            @{ Name = 'A new value of the plan'; Changes = @(@{ Path = 'Payments.Python/packages/payments/src/payments/payment_note.py'; From = 'Contracts.Python/packages/contracts/src/contracts/request_payment.py'; Replace = [ordered]@{ 'RequestPayment' = 'PaymentNote' } }
                    @{ Path = 'Payments.Python/packages/payments/src/payments/__init__.py'; Old = '__all__ = ['; New = "from .payment_note import PaymentNote`n`n__all__ = [`"PaymentNote`", " }) }
        )
        Output     = '.rac/inspect/python-declarations.json'
        # A private use of the field in the plan, by a keyword argument and through the type, which the patch must rename
        # with the field when the system renames it.
        Patch      = @{ Use = @{ Path = 'Payments.Python/packages/payments/src/payments/payment_adapter.py'; Old = '    def _remember('
                New = "    def _last(self) -> str:`n        from contracts import RequestPayment`n`n        request = RequestPayment(order_id=`"order-1`", attempt=`"1`")`n        return request.attempt`n`n    def _remember(" }
            Field = 'Contracts.Python/packages/contracts/src/contracts/request_payment.py'; Declared = '    try_count: str'; Used = 'return request.try_count' }
    }
    typescript = @{
        Plan       = 'Orders'
        Other      = 'Payments'
        Ambiguity  = 'A field that is gone while another is new'
        Private    = @{ Path = 'Orders.TypeScript/packages/orders/src/order-coordinator.ts'; Old = '  // The state goes here.'
            New = "  #attempts = new Map<string, number>();`n`n  #remember(orderId: string, attempt: number): void {`n    this.#attempts.set(orderId, attempt);`n  }" }
        Ambiguous  = @{ Path = 'Contracts.TypeScript/packages/contracts/src/request-payment.ts'
            Old = "  readonly orderId: string;`n  readonly attempt: number;`n`n  constructor(orderId: string, attempt: number) {`n    this.orderId = orderId;"
            New = "  readonly orderRef: string;`n  readonly attempt: number;`n`n  constructor(orderRef: string, attempt: number) {`n    this.orderRef = orderRef;" }
        Field      = @{ Path = 'Contracts.TypeScript/packages/contracts/src/request-payment.ts'; Old = '  readonly attempt: number;'; New = '  readonly attempt: string;' }
        Operation  = @{ Path = 'Orders.TypeScript/packages/orders/src/order-coordinator.ts'; Old = '  /** SAGA:OP-HANDLE */'
            New = "  cancel(orderId: string): void {`n    void orderId;`n    throw new Error(`"Not yet implemented`");`n  }`n`n  /** SAGA:OP-HANDLE */" }
        Subjects   = 'RequestPayment.OrderRef', 'OrderCoordinator.Cancel', 'RequestPayment.Attempt'
        Reverse    = @(
            @{ Name = 'A new optional field'; Changes = @(@{ Path = 'Contracts.TypeScript/packages/contracts/src/request-payment.ts'
                        Old = "  readonly attempt: number;`n`n  constructor(orderId: string, attempt: number) {`n    this.orderId = orderId;`n    this.attempt = attempt;"
                        New = "  readonly attempt: number;`n  readonly currency: string | undefined;`n`n  constructor(orderId: string, attempt: number, currency: string | undefined) {`n    this.orderId = orderId;`n    this.attempt = attempt;`n    this.currency = currency;" }) }
            @{ Name = 'An optional value'; Changes = @(@{ Path = 'Contracts.TypeScript/packages/contracts/src/request-payment.ts'
                        Old = "  readonly attempt: number;`n`n  constructor(orderId: string, attempt: number) {"; New = "  readonly attempt: number | undefined;`n`n  constructor(orderId: string, attempt: number | undefined) {" }) }
            @{ Name = 'A list'; Changes = @(@{ Path = 'Contracts.TypeScript/packages/contracts/src/request-payment.ts'
                        Old = "  readonly attempt: number;`n`n  constructor(orderId: string, attempt: number) {"; New = "  readonly attempt: readonly number[];`n`n  constructor(orderId: string, attempt: readonly number[]) {" }) }
            @{ Name = 'A decided rename'; Changes = @(@{ Path = 'Contracts.TypeScript/packages/contracts/src/request-payment.ts'
                        Old = "  readonly attempt: number;`n`n  constructor(orderId: string, attempt: number) {`n    this.orderId = orderId;`n    this.attempt = attempt;"
                        New = "  readonly tries: number;`n`n  constructor(orderId: string, tries: number) {`n    this.orderId = orderId;`n    this.tries = tries;" }) }
            @{ Name = 'A new value of the plan'; Changes = @(@{ Path = 'Orders.TypeScript/packages/orders/src/payment-note.ts'; From = 'Contracts.TypeScript/packages/contracts/src/request-payment.ts'; Replace = [ordered]@{ 'RequestPayment' = 'PaymentNote' } }
                    @{ Path = 'Orders.TypeScript/packages/orders/src/index.ts'; Append = "export { PaymentNote } from `"./payment-note.ts`";`n" }) }
        )
        Output     = '.rac/inspect/typescript-declarations.json'
        # A private use of the field in the plan, which the patch must rename with the field when the system renames it.
        Patch      = @{ Use = @{ Path = 'Orders.TypeScript/packages/orders/src/order-coordinator.ts'; Old = '  #remember('
                New = "  #last(request: import(`"@rac-local/contracts`").RequestPayment): string {`n    return request.attempt;`n  }`n`n  #remember(" }
            Field = 'Contracts.TypeScript/packages/contracts/src/request-payment.ts'; Declared = 'readonly tryCount: string;'; Used = 'return request.tryCount;' }
    }
}

function Update-AttemptPayload {
    <#
    .SYNOPSIS
    Makes the payloads of RequestPayment agree with an attempt that is text, as its author does when the type changes.
    .DESCRIPTION
    The payloads under <models>/payloads/RequestPayment are the system's. Once attempt is a String, a number is refused
    and text is accepted, so the valid payloads give attempt as text, the one with a fraction of zero becomes invalid,
    and the one that gave attempt as text is removed. Without that, rac design generate refuses Contracts.
    .PARAMETER Models
    The folder of the manifest, with its payloads folder.
    #>
    [CmdletBinding(SupportsShouldProcess)]
    param([Parameter(Mandatory)][string]$Models)
    $payloads = [IO.Path]::Combine($Models, 'payloads', 'RequestPayment')
    $utf8 = [Text.UTF8Encoding]::new($false)
    if ($PSCmdlet.ShouldProcess($payloads, 'Give attempt as text')) {
        [IO.File]::WriteAllText([IO.Path]::Combine($payloads, 'valid', 'first.json'), "{`"orderId`": `"order-1`", `"attempt`": `"1`"}`n", $utf8)
        [IO.File]::WriteAllText([IO.Path]::Combine($payloads, 'valid', 'attribute-of-a-later-version.json'), "{`"orderId`": `"order-2`", `"attempt`": `"2`", `"currency`": `"EUR`"}`n", $utf8)
        Move-Item -LiteralPath ([IO.Path]::Combine($payloads, 'valid', 'attempt-with-a-fraction-of-zero.json')) -Destination ([IO.Path]::Combine($payloads, 'invalid', 'attempt-with-a-fraction-of-zero.json'))
        Remove-Item -LiteralPath ([IO.Path]::Combine($payloads, 'invalid', 'attempt-as-text.json'))
    }
}

function Rename-PayloadField {
    <#
    .SYNOPSIS
    Renames a field in every payload of a message, valid or invalid, so that each one keeps its verdict when the system
    renames the attribute.
    #>
    [CmdletBinding(SupportsShouldProcess)]
    param(
        [Parameter(Mandatory)][string]$Models,
        [Parameter(Mandatory)][string]$Message,
        [Parameter(Mandatory)][string]$Old,
        [Parameter(Mandatory)][string]$New
    )
    foreach ($file in Get-ChildItem -LiteralPath ([IO.Path]::Combine($Models, 'payloads', $Message)) -Recurse -Filter '*.json') {
        $text = [IO.File]::ReadAllText($file.FullName)
        $renamed = $text.Replace("`"$Old`":", "`"$New`":")
        if ($renamed -cne $text -and $PSCmdlet.ShouldProcess($file.FullName, "Rename the field $Old to $New")) {
            [IO.File]::WriteAllText($file.FullName, $renamed, [Text.UTF8Encoding]::new($false))
        }
    }
}

function Invoke-Regeneration {
    <#
    .SYNOPSIS
    Generates a plan again after its design changed, and applies it when it only rewrites RaC's own files.
    .DESCRIPTION
    A change of a message's type changes what RaC writes from it, such as the JSON codec of a shared package and the
    tests of its payloads: those files are updated, and no file of a developer may be created, kept back or in conflict.
    The generation that follows must be clean. Returns the files that were rewritten, as directory/path, with the
    .rac-scaffold.json of each workspace that changed, and the problems.
    .PARAMETER Rac
    The rac.dll, which dotnet runs.
    .PARAMETER Generate
    The arguments of rac design generate, from the manifest.
    .PARAMETER Manifest
    The manifest, for rac design apply.
    #>
    [CmdletBinding(SupportsShouldProcess)]
    param(
        [Parameter(Mandatory)][string]$Rac,
        [Parameter(Mandatory)][string[]]$Generate,
        [Parameter(Mandatory)][string]$Manifest
    )
    $problems = [Collections.Generic.List[string]]::new()
    $updated = @()
    $preview = Invoke-RacDesign -Rac $Rac -Arguments $Generate -Expect 0, 1, 2, 3
    if ($preview.Answer.status -eq 'pending') {
        $changes = @(foreach ($workspace in $preview.Answer.workspaces) {
                foreach ($file in $workspace.files | Where-Object action -NE 'preserve') { [pscustomobject]@{ Path = "$($workspace.directory)/$($file.path)"; Action = $file.action } }
            })
        $other = @($changes | Where-Object Action -NE 'update')
        if ($other.Count) { $problems.Add("After the apply, rac design generate does more than rewrite RaC's files: $(($other | ForEach-Object { "$($_.Action) $($_.Path)" }) -join ', ').") }
        elseif ($PSCmdlet.ShouldProcess($Manifest, 'Apply the generation')) {
            $null = Invoke-RacDesign -Rac $Rac -Arguments 'apply', $Manifest, '--proposal', $preview.Answer.token
            # With the record of what RaC wrote in each workspace that changed.
            $updated = @($changes | ForEach-Object Path) + @($changes | ForEach-Object { "$($_.Path.Split('/')[0])/.rac-scaffold.json" } | Sort-Object -Unique)
        }
    }
    elseif ($preview.Answer.status -ne 'clean') { $problems.Add("After the apply, rac design generate says '$($preview.Answer.status)': $(@($preview.Answer.diagnostics | ForEach-Object message) -join ' ')") }
    $again = Invoke-RacDesign -Rac $Rac -Arguments $Generate -Expect 0, 1, 2, 3
    if ($again.Answer.status -ne 'clean') { $problems.Add("The generation after the apply is not clean the second time: '$($again.Answer.status)'.") }
    [pscustomobject]@{ Updated = $updated; Problems = @($problems) }
}

# The token of an inspection that rac answered with --json, or nothing when it gives none.
function Get-InspectionToken($Inspection) { if ($Inspection.Answer.PSObject.Properties['token']) { $Inspection.Answer.token } }

# Each finding of an inspection as kind, subject and owner, such as 'proposal RequestPayment.Attempt -> models/system/SagaMessages.sysml'.
function Get-InspectionFinding($Inspection) { @($Inspection.Answer.findings | ForEach-Object { "$($_.kind) $($_.subject)$(if ($_.PSObject.Properties['owner'] -and $_.owner) { " -> $($_.owner)" })" }) }

# What each change of Reverse proposes, the same in every language: the subject, the rule, what the edit of
# SagaMessages.sysml writes, and the decision that the inspection is given.
$script:reverse = @(
    @{ Subject = 'RequestPayment.Currency'; Rule = 'field-to-attribute'; After = '        attribute currency : String [0..1] { @Id { id = "request-payment-currency"; } }' }
    @{ Subject = 'RequestPayment.Attempt'; Rule = 'multiplicity-to-multiplicity'; After = ' [0..1]' }
    @{ Subject = 'RequestPayment.Attempt'; Rule = 'multiplicity-to-multiplicity'; After = ' [*]' }
    @{ Subject = 'RequestPayment.Tries'; Rule = 'name-to-name'; After = 'tries'; Decide = 'RequestPayment.Tries=rename' }
    # No text of the system changes: the type goes to the refinement of the plan.
    @{ Subject = 'PaymentNote'; Rule = 'type-to-refinement'; After = $null; Refined = $true }
)

function Test-ProductInspection {
    <#
    .SYNOPSIS
    Changes the code of a plan that was generated from the Saga system in a language other than C#, reads it with that
    language's own parser, and takes the changes back to the system: Payments for PHP, PowerShell and Python, Orders for Rust and TypeScript.
    .DESCRIPTION
    Runs the parser of the language as rac design inspect does: with the language's tool on Windows when this computer
    has it, otherwise in the workspace's container.
    1. The designs are accepted, and the plan is generated with Contracts. An inspection of the code that nobody changed
       is clean, and the parser writes for each workspace exactly the declarations that tests/RaC.Modeling.Tests has as a
       fixture, Fixtures/Declarations/<language>/<product>.declarations.json.
    2. A private change is clean: it is no part of the design.
    3. A public change that has two readings is ambiguous: one finding, and nothing to apply. It is undone again. In PHP,
       a method that the transformer writes the same way for a property and an operation; in Rust, a renamed field.
       Then each change of RequestPayment that another reverse rule takes back, undone after its inspection: a new
       optional field, an optional value, a list, and a renamed field with --decide. Each is one proposal with one edit
       of SagaMessages.sysml, the same in every language. Last, a new value of the plan, PaymentNote: one proposal for
       the refinement file of the plan, and no edit of the system.
    4. A field of a shared message changes its type, and the component gets a public operation: two proposals, one for
       the system text and one for the refinement of the plan, which name the other plan among those that the type
       concerns. The payloads of the message follow the new type first (Update-AttemptPayload).
    5. rac design apply with the token: only the baseline, the refinement and the messages of the system change.
    6. The round trip is then empty: inspect and derive are clean, and generate rewrites only RaC's own files, such as
       the codec of the message, after which it is clean. Only those files and the records of the code changed.
    7. For a language that rac design patch makes (TypeScript, Python): the system renames the field, which a private method of
       the plan uses, and the rename is accepted with the payloads. Inspect finds the code out of sync, and rac design
       patch renames the field with its use in the other workspace, which rac design apply writes. Inspect is then
       clean, and generate rewrites only RaC's own files.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        # The rac.dll, which dotnet runs.
        [Parameter(Mandatory)][string]$Rac,
        [Parameter(Mandatory)][string]$Target,
        [Parameter(Mandatory)][string]$Copy
    )
    $edits = $script:edits[$Target]
    if (-not $edits) { throw "Test-DesignInspection has no edits for $Target yet." }
    $problems = [Collections.Generic.List[string]]::new()
    $manifest = [IO.Path]::Combine($Copy, 'models', 'plans.yaml')
    $messages = [IO.Path]::Combine($Copy, 'models', 'system', 'SagaMessages.sysml')
    $plan = $edits.Plan
    $refinement = "design/$plan.design.uml"
    $inspect = 'inspect', $manifest, '--from', $Target, '--plan', $plan
    function Edit([hashtable]$Edit) {
        $path = [IO.Path]::Combine($Copy, $Edit.Path)
        if ($Edit['From']) {
            $text = [IO.File]::ReadAllText([IO.Path]::Combine($Copy, $Edit.From))
            foreach ($pair in $Edit.Replace.GetEnumerator()) { $text = $text.Replace($pair.Key, $pair.Value) }
            New-Item -ItemType Directory -Path (Split-Path $path -Parent) -Force | Out-Null
            [IO.File]::WriteAllText($path, $text, [Text.UTF8Encoding]::new($false))
        }
        elseif ($Edit['Append']) { [IO.File]::AppendAllText($path, $Edit.Append, [Text.UTF8Encoding]::new($false)) }
        else { Edit-TextOnce -Path $path -Old $Edit.Old -New $Edit.New }
    }

    # 1. Accept the designs, generate the code, and inspect it as it was written.
    $derived = Invoke-RacDesign -Rac $Rac -Arguments 'derive', $manifest -Expect 1
    $null = Invoke-RacDesign -Rac $Rac -Arguments 'apply', $manifest, '--proposal', $derived.Answer.token
    $generate = 'generate', $manifest, '--plan', $plan, '--target', $Target
    $preview = Invoke-RacDesign -Rac $Rac -Arguments $generate -Expect 1
    $null = Invoke-RacDesign -Rac $Rac -Arguments 'apply', $manifest, '--proposal', $preview.Answer.token
    $workspaces = @($preview.Answer.workspaces)
    $untouched = Invoke-RacDesign -Rac $Rac -Arguments $inspect -Expect 0, 1, 2, 3
    if ($untouched.Answer.status -ne 'clean') { $problems.Add("rac design inspect says '$($untouched.Answer.status)' about code that nobody changed: $((Get-InspectionFinding $untouched) -join '; ') $($untouched.Answer.message)") }
    foreach ($workspace in $workspaces) {
        $written = [IO.Path]::Combine($Copy, $workspace.directory, $edits.Output)
        $fixture = [IO.Path]::Combine($WorkspaceRoot, 'tests', 'RaC.Modeling.Tests', 'Fixtures', 'Declarations', $Target, "$($workspace.product).declarations.json")
        if (-not (Test-Path -LiteralPath $written)) { $problems.Add("The parser wrote no $($edits.Output) in $($workspace.directory).") }
        elseif ([IO.File]::ReadAllText($written).Replace("`r`n", "`n") -cne [IO.File]::ReadAllText($fixture).Replace("`r`n", "`n")) {
            # The later inspections write the file again: what the parser wrote for the code that nobody changed is kept beside the copy.
            $kept = [IO.Path]::Combine((Split-Path $Copy -Parent), 'declarations', $Target, "$($workspace.product).declarations.json")
            New-Item -ItemType Directory -Path (Split-Path $kept -Parent) -Force | Out-Null
            Copy-Item -LiteralPath $written -Destination $kept -Force
            $problems.Add("The parser of $Target does not write the fixture $fixture for $($workspace.directory) any more: compare it with $kept (-Keep leaves it), and update the fixture with the tests that read it.")
        }
    }

    # 2. A private change.
    Edit $edits.Private
    $private = Invoke-RacDesign -Rac $Rac -Arguments $inspect -Expect 0, 1, 2, 3
    if ($private.Answer.status -ne 'clean') { $problems.Add("A private change is not clean: $((Get-InspectionFinding $private) -join '; ')") }

    # 3. A change with two readings.
    $changed = [IO.Path]::Combine($Copy, $edits.Ambiguous.Path)
    $beforeAmbiguous = [IO.File]::ReadAllBytes($changed)
    Edit $edits.Ambiguous
    $ambiguous = Invoke-RacDesign -Rac $Rac -Arguments $inspect -Expect 0, 1, 2, 3
    if ("$(Get-InspectionFinding $ambiguous)" -ne "ambiguous $($edits.Subjects[0])" -or (Get-InspectionToken $ambiguous)) {
        $problems.Add("$($edits.Ambiguity) finds '$((Get-InspectionFinding $ambiguous) -join "', '")' with token '$(Get-InspectionToken $ambiguous)', not one ambiguous $($edits.Subjects[0]) and no token.")
    }
    [IO.File]::WriteAllBytes($changed, $beforeAmbiguous)

    # 3b. The other reverse rules, with what the parser reads of each change.
    $reversed = @(for ($index = 0; $index -lt $script:reverse.Count; $index++) {
            $case = $edits.Reverse[$index]
            $wanted = $script:reverse[$index]
            $paths = @($case.Changes | ForEach-Object { [IO.Path]::Combine($Copy, $_.Path) } | Sort-Object -Unique)
            $kept = @{}
            foreach ($path in $paths) { if (Test-Path -LiteralPath $path) { $kept[$path] = [IO.File]::ReadAllBytes($path) } }
            foreach ($change in $case.Changes) { Edit $change }
            $arguments = $inspect + @(if ($wanted['Decide']) { '--decide', $wanted['Decide'] })
            $answer = Invoke-RacDesign -Rac $Rac -Arguments $arguments -Expect 0, 1, 2, 3
            # A file that the case made is removed again.
            foreach ($path in $paths) { if ($kept.ContainsKey($path)) { [IO.File]::WriteAllBytes($path, $kept[$path]) } else { Remove-Item -LiteralPath $path } }
            $found = @($answer.Answer.findings)
            $written = @($answer.Answer.edits)
            $shown = "$($case.Name): $((Get-InspectionFinding $answer) -join '; ') $(@($written | ForEach-Object { "$($_.line),$($_.column) '$($_.after)'" }) -join '; ')"
            $wrong = if ($wanted['Refined']) { $written.Count -ne 0 -or $found.Count -ne 1 -or "$($found[0].PSObject.Properties['owner'].Value)" -cne "models/$refinement" }
            else { $written.Count -ne 1 -or $written[0].after.TrimEnd("`r", "`n") -cne $wanted.After }
            if ($found.Count -ne 1 -or $found[0].kind -ne 'proposal' -or $found[0].subject -cne $wanted.Subject -or $found[0].rule -notlike "$($wanted.Rule)@*" -or $wrong -or -not (Get-InspectionToken $answer)) {
                $what = if ($wanted['Refined']) { "that goes to models/$refinement" } else { "that writes '$($wanted.After)'" }
                $problems.Add("$($case.Name) of $($wanted.Subject) is not one proposal of $($wanted.Rule) $what`: $shown $($answer.Answer.message)")
            }
            $shown
        })

    # 4. A type of a shared field, and a public operation. The payloads of the message are the system's, and follow.
    Edit $edits.Field
    Edit $edits.Operation
    Update-AttemptPayload -Models ([IO.Path]::Combine($Copy, 'models'))
    $modelsBefore = Get-SourceDigest -Path ([IO.Path]::Combine($Copy, 'models'))
    $messagesBefore = [IO.File]::ReadAllText($messages)
    $codeBefore = @{}
    foreach ($workspace in $workspaces) { $codeBefore[$workspace.directory] = Get-SourceDigest -Path ([IO.Path]::Combine($Copy, $workspace.directory)) }
    $inspection = Invoke-RacDesign -Rac $Rac -Arguments $inspect -Expect 0, 1, 2, 3
    $shown = Get-InspectionFinding $inspection
    $expected = "proposal $($edits.Subjects[1]) -> models/$refinement", "proposal $($edits.Subjects[2]) -> models/system/SagaMessages.sysml"
    if (Compare-Object ($shown | Sort-Object) ($expected | Sort-Object)) { $problems.Add("The inspection found '$($shown -join "', '")', not '$($expected -join "', '")'.") }
    $shared = @($inspection.Answer.findings) | Where-Object subject -EQ $edits.Subjects[2]
    if ($shared -and -not (@($shared.impact) -match "^uses it: $($edits.Other) \(")) { $problems.Add("The change of $($edits.Subjects[2]) does not name $($edits.Other) and its languages: $(@($shared.impact) -join '; ').") }

    # 5. Apply what was reviewed.
    $written = @()
    if (-not (Get-InspectionToken $inspection)) { $problems.Add('The inspection gives no token to apply.') }
    else {
        $applied = Invoke-RacDesign -Rac $Rac -Arguments 'apply', $manifest, '--proposal', $inspection.Answer.token -Expect 0, 1, 2, 3
        $written = @($applied.Answer.written | ForEach-Object { "$($_.action) $($_.path)" })
        if ($applied.ExitCode -ne 0) { $problems.Add("rac design apply exited with $($applied.ExitCode): $($applied.Answer.message)") }
    }
    if ([IO.File]::ReadAllText($messages) -cne $messagesBefore.Replace("attribute attempt : Integer {`n            doc /* 1 for", "attribute attempt : String {`n            doc /* 1 for").Replace(
            "attribute attempt : Integer {`r`n            doc /* 1 for", "attribute attempt : String {`r`n            doc /* 1 for")) {
        $problems.Add('SagaMessages.sysml does not differ from what it was by the type of RequestPayment.attempt alone.')
    }
    $modelsAfter = Get-SourceDigest -Path ([IO.Path]::Combine($Copy, 'models'))
    $moved = @($modelsAfter.Keys + $modelsBefore.Keys | Sort-Object -Unique | Where-Object { $modelsBefore[$_] -ne $modelsAfter[$_] })
    $allowed = 'baseline.json', $refinement, 'system/SagaMessages.sysml'
    if (Compare-Object $moved $allowed) { $problems.Add("The files of the models that changed are '$($moved -join "', '")', not '$($allowed -join "', '")'.") }

    # 6. The round trip is empty.
    foreach ($check in @{ Name = 'inspect'; Arguments = $inspect }, @{ Name = 'derive'; Arguments = 'derive', $manifest }) {
        $again = Invoke-RacDesign -Rac $Rac -Arguments $check.Arguments -Expect 0, 1, 2, 3
        if ($again.Answer.status -ne 'clean') { $problems.Add("After the apply, rac design $($check.Name) says '$($again.Answer.status)', not 'clean'.") }
    }
    $regenerated = Invoke-Regeneration -Rac $Rac -Generate $generate -Manifest $manifest
    foreach ($problem in $regenerated.Problems) { $problems.Add($problem) }
    $rewritten = @(foreach ($workspace in $workspaces) {
            $now = Get-SourceDigest -Path ([IO.Path]::Combine($Copy, $workspace.directory))
            foreach ($path in @($codeBefore[$workspace.directory].Keys) + @($now.Keys) | Sort-Object -Unique) {
                if ($path -ne '.rac-design.json' -and "$($workspace.directory)/$path" -notin $regenerated.Updated -and $codeBefore[$workspace.directory][$path] -ne $now[$path]) { "$($workspace.directory)/$path" }
            }
        })
    if ($rewritten.Count) { $problems.Add("The apply or the generation changed files of the code: $($rewritten -join ', ').") }

    # 7. The system renames a field that the code of the plan uses, and the patch follows it.
    $patched = @()
    $patchedFiles = @()
    if ($edits['Patch']) {
        Edit $edits.Patch.Use
        Edit-TextOnce -Path $messages -Old 'attribute attempt : String {' -New 'attribute tryCount : String {'
        Rename-PayloadField -Models ([IO.Path]::Combine($Copy, 'models')) -Message 'RequestPayment' -Old 'attempt' -New 'tryCount'
        $renamed = Invoke-RacDesign -Rac $Rac -Arguments 'derive', $manifest -Expect 1
        $null = Invoke-RacDesign -Rac $Rac -Arguments 'apply', $manifest, '--proposal', $renamed.Answer.token
        $behind = Invoke-RacDesign -Rac $Rac -Arguments $inspect -Expect 0, 1, 2, 3
        $behindShown = @(Get-InspectionFinding $behind)
        if ("$behindShown" -ne 'out-of-sync RequestPayment.Attempt') { $problems.Add("After the system renamed the field, rac design inspect finds '$($behindShown -join "', '")', not one out-of-sync RequestPayment.Attempt.") }
        $patch = Invoke-RacDesign -Rac $Rac -Arguments 'patch', $manifest, '--plan', $plan, '--target', $Target -Expect 0, 1, 2, 3
        $patched = @($patch.Answer.patched | ForEach-Object { "$($_.subject): $($_.fix)" })
        $patchedFiles = @($patch.Answer.files | ForEach-Object { "$($_.action) $($_.path)" })
        if ($patch.ExitCode -ne 1 -or -not $patch.Answer.token -or $patched.Count -ne 1) { $problems.Add("rac design patch exited with $($patch.ExitCode) and patches '$($patched -join "', '")', not the one field: $($patch.Answer.message)") }
        else {
            $applied = Invoke-RacDesign -Rac $Rac -Arguments 'apply', $manifest, '--proposal', $patch.Answer.token -Expect 0, 1, 2, 3
            if ($applied.ExitCode -ne 0) { $problems.Add("rac design apply of the patch exited with $($applied.ExitCode): $($applied.Answer.message)") }
        }
        if (-not [IO.File]::ReadAllText([IO.Path]::Combine($Copy, $edits.Patch.Field)).Contains($edits.Patch.Declared) -or
            -not [IO.File]::ReadAllText([IO.Path]::Combine($Copy, $edits.Patch.Use.Path)).Contains($edits.Patch.Used)) {
            $problems.Add("The patch did not rename the field of RequestPayment and its use in $($edits.Patch.Use.Path).")
        }
        $followed = Invoke-RacDesign -Rac $Rac -Arguments $inspect -Expect 0, 1, 2, 3
        if ($followed.Answer.status -ne 'clean') { $problems.Add("After the patch, rac design inspect says '$($followed.Answer.status)': $((Get-InspectionFinding $followed) -join '; ')") }
        $repatched = Invoke-Regeneration -Rac $Rac -Generate $generate -Manifest $manifest
        foreach ($problem in $repatched.Problems) { $problems.Add($problem) }
    }

    [pscustomobject]@{
        Patched   = $patched
        Patch     = $patchedFiles
        Findings  = @(@(Get-InspectionFinding $ambiguous) + @($shown))
        Reverse   = $reversed
        Impact    = @(if ($shared) { $shared.impact })
        Edits     = @($inspection.Answer.edits | ForEach-Object { "$($_.path)($($_.line),$($_.column)): $($_.before) -> $($_.after)" })
        Written   = $written
        Rewritten = $rewritten
        Generated = $regenerated.Updated
        Problems  = @($problems)
    }
}

function Test-DesignInspection {
    <#
    .SYNOPSIS
    Changes the C# that was generated from the Saga system, builds it, and takes the changes back to the system.
    .DESCRIPTION
    Works on a copy of the Saga fixture of tests/RaC.Modeling.Tests, under .rac/design-inspection, with the rac of this
    repository's sources and the .NET SDK of this computer:
    1. The designs are accepted, and the C# of Orders is generated with the shared package that it imports.
       rac design inspect must find nothing to say about code that nobody changed.
    2. Someone changes the code: a public operation is added to the component class of Orders, and a field of a shared
       message changes its type. The payloads of the message follow the new type (Update-AttemptPayload). The JSON codec
       that RaC wrote still reads the old type, so the code is built once it is generated again (step 5).
    3. rac design inspect --from csharp reads the sources. It must propose the operation as a refinement of Orders, and
       the type as an edit of the system text, and name Payments among those that the type concerns.
    4. rac design apply with the token of the review. The system text must differ by that one type, and every other
       file of the models must keep its bytes.
    5. The round trip must then be empty: inspect and derive are clean, and generate rewrites only RaC's own files, the
       codec and the tests of the payloads, after which it is clean. No other file of the code was rewritten. The
       workspaces are then built, so that what was inspected is C# that compiles with what RaC writes.
    6. The designs are exported for another tool, with the record of what the files hold (.rac-uml.json), and rac design
       inspect --from uml must find them unchanged.
    7. The system renames the field, which a private method of Orders uses, and the rename is accepted with the payloads
       (Rename-PayloadField). rac design inspect finds the code out of sync, and rac design patch renames the field with
       its use, which rac design apply writes. Inspect is then clean, generate rewrites only RaC's own files, and the
       workspaces build again.
    Returns one object with the findings, the files that were written and the problems. Throws when there is a problem,
    unless -PassThru is given.
    .PARAMETER Keep
    Leave the copy in place, to look at what was written. The object names its folder.
    .PARAMETER PassThru
    Return the object even when there is a problem, instead of throwing.
    #>
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][string]$WorkspaceRoot,
        [string]$Target = 'csharp',
        [string]$Framework = 'net11.0',
        [string]$Configuration = 'Release',
        [switch]$NoBuild,
        [switch]$Keep,
        [switch]$PassThru
    )
    $models = [IO.Path]::Combine($WorkspaceRoot, 'tests', 'RaC.Modeling.Tests', 'Fixtures', 'Saga', 'models')
    $rac = Get-RacCli -WorkspaceRoot $WorkspaceRoot -Framework $Framework -Configuration $Configuration -NoBuild:$NoBuild

    if ($Target -ne 'csharp') {
        $run = [IO.Path]::Combine($WorkspaceRoot, '.rac', 'design-inspection', [guid]::NewGuid().ToString('N'))
        $copy = [IO.Path]::Combine($run, 'workspace')
        try {
            New-Item -ItemType Directory -Path $copy -Force | Out-Null
            Copy-Item -LiteralPath $models -Destination ([IO.Path]::Combine($copy, 'models')) -Recurse
            $result = Test-ProductInspection -WorkspaceRoot $WorkspaceRoot -Rac $rac -Target $Target -Copy $copy
            $result | Add-Member -NotePropertyName Folder -NotePropertyValue $(if ($Keep) { $copy } else { $null })
        }
        finally {
            if (-not $Keep) { Remove-Item -LiteralPath $run -Recurse -Force -ErrorAction SilentlyContinue }
        }
        if ($result.Problems.Count -and -not $PassThru) { throw "The inspection of changed $Target does not behave as the reverse direction must:`n$($result.Problems -join "`n")" }
        return $result
    }

    $run = [IO.Path]::Combine($WorkspaceRoot, '.rac', 'design-inspection', [guid]::NewGuid().ToString('N'))
    $copy = [IO.Path]::Combine($run, 'workspace')
    $problems = [Collections.Generic.List[string]]::new()
    $packagesBefore = $env:NUGET_PACKAGES
    try {
        New-Item -ItemType Directory -Path $copy -Force | Out-Null
        Copy-Item -LiteralPath $models -Destination ([IO.Path]::Combine($copy, 'models')) -Recurse
        $manifest = [IO.Path]::Combine($copy, 'models', 'plans.yaml')
        $messages = [IO.Path]::Combine($copy, 'models', 'system', 'SagaMessages.sysml')
        $inspect = 'inspect', $manifest, '--from', 'csharp', '--plan', 'Orders'

        # 1. Accept the designs, generate the code, and inspect it as it was written.
        $derived = Invoke-RacDesign -Rac $rac -Arguments 'derive', $manifest -Expect 1
        $null = Invoke-RacDesign -Rac $rac -Arguments 'apply', $manifest, '--proposal', $derived.Answer.token
        $generate = 'generate', $manifest, '--plan', 'Orders', '--target', 'csharp'
        $preview = Invoke-RacDesign -Rac $rac -Arguments $generate -Expect 1
        $null = Invoke-RacDesign -Rac $rac -Arguments 'apply', $manifest, '--proposal', $preview.Answer.token
        $workspaces = @($preview.Answer.workspaces)
        $untouched = Invoke-RacDesign -Rac $rac -Arguments $inspect -Expect 0, 1, 2, 3
        if ($untouched.Answer.status -ne 'clean') { $problems.Add("rac design inspect says '$($untouched.Answer.status)' about code that nobody changed.") }

        # 2. Change the code. The payloads of the message are the system's, and follow.
        Edit-TextOnce -Path ([IO.Path]::Combine($copy, 'Orders.CSharp', 'Orders.CSharp', 'OrderCoordinator.cs')) -Old '    public bool PaymentRetry' `
            -New "    public bool CancelOrder(string orderId) => false;`n    public bool PaymentRetry"
        Edit-TextOnce -Path ([IO.Path]::Combine($copy, 'Contracts.CSharp', 'Contracts.CSharp', 'RequestPayment.cs')) -Old 'int Attempt' -New 'string Attempt'
        Update-AttemptPayload -Models ([IO.Path]::Combine($copy, 'models'))
        $modelsBefore = Get-SourceDigest -Path ([IO.Path]::Combine($copy, 'models'))
        $messagesBefore = [IO.File]::ReadAllText($messages)
        $codeBefore = @{}
        foreach ($workspace in $workspaces) { $codeBefore[$workspace.directory] = Get-SourceDigest -Path ([IO.Path]::Combine($copy, $workspace.directory)) }

        # 3. Inspect: one proposal for the plan, one for the system.
        $inspection = Invoke-RacDesign -Rac $rac -Arguments $inspect -Expect 1
        $findings = @($inspection.Answer.findings)
        $shown = @($findings | ForEach-Object { "$($_.kind) $($_.subject) -> $($_.owner)" })
        $expected = 'proposal OrderCoordinator.CancelOrder -> models/design/Orders.design.uml', 'proposal RequestPayment.Attempt -> models/system/SagaMessages.sysml'
        if (Compare-Object ($shown | Sort-Object) ($expected | Sort-Object)) { $problems.Add("The inspection found '$($shown -join "', '")', not '$($expected -join "', '")'.") }
        $shared = $findings | Where-Object subject -EQ 'RequestPayment.Attempt'
        if ($shared -and -not (@($shared.impact) -match '^uses it: Payments \(.*php')) { $problems.Add("The change of RequestPayment.Attempt does not name Payments and PHP: $(@($shared.impact) -join '; ').") }
        if (-not (Get-InspectionToken $inspection)) { $problems.Add('The inspection gives no token to apply.') }

        # 4. Apply what was reviewed.
        $written = @()
        if ($inspection.Answer.token) {
            $applied = Invoke-RacDesign -Rac $rac -Arguments 'apply', $manifest, '--proposal', $inspection.Answer.token -Expect 0, 1, 2, 3
            $written = @($applied.Answer.written | ForEach-Object { "$($_.action) $($_.path)" })
            if ($applied.ExitCode -ne 0) { $problems.Add("rac design apply exited with $($applied.ExitCode): $($applied.Answer.message)") }
        }
        $messagesAfter = [IO.File]::ReadAllText($messages)
        if ($messagesAfter -cne $messagesBefore.Replace("attribute attempt : Integer {`n            doc /* 1 for", "attribute attempt : String {`n            doc /* 1 for").Replace(
                "attribute attempt : Integer {`r`n            doc /* 1 for", "attribute attempt : String {`r`n            doc /* 1 for")) {
            $problems.Add('SagaMessages.sysml does not differ from what it was by the type of RequestPayment.attempt alone.')
        }
        $modelsAfter = Get-SourceDigest -Path ([IO.Path]::Combine($copy, 'models'))
        $moved = @($modelsAfter.Keys + $modelsBefore.Keys | Sort-Object -Unique | Where-Object { $modelsBefore[$_] -ne $modelsAfter[$_] })
        $allowed = 'baseline.json', 'design/Orders.design.uml', 'system/SagaMessages.sysml'
        if (Compare-Object $moved $allowed) { $problems.Add("The files of the models that changed are '$($moved -join "', '")', not '$($allowed -join "', '")'.") }

        # 5. The round trip is empty in both directions, once RaC has rewritten its own files.
        foreach ($check in @{ Name = 'inspect'; Arguments = $inspect }, @{ Name = 'derive'; Arguments = 'derive', $manifest }) {
            $again = Invoke-RacDesign -Rac $rac -Arguments $check.Arguments -Expect 0, 1, 2, 3
            if ($again.Answer.status -ne 'clean') { $problems.Add("After the apply, rac design $($check.Name) says '$($again.Answer.status)', not 'clean'.") }
        }
        $regenerated = Invoke-Regeneration -Rac $rac -Generate $generate -Manifest $manifest
        foreach ($problem in $regenerated.Problems) { $problems.Add($problem) }
        $rewritten = @(foreach ($workspace in $workspaces) {
                $now = Get-SourceDigest -Path ([IO.Path]::Combine($copy, $workspace.directory))
                foreach ($path in @($codeBefore[$workspace.directory].Keys) + @($now.Keys) | Sort-Object -Unique) {
                    # The record of what the code agrees with is the one file of a workspace that an inspection writes.
                    if ($path -ne '.rac-design.json' -and "$($workspace.directory)/$path" -notin $regenerated.Updated -and $codeBefore[$workspace.directory][$path] -ne $now[$path]) { "$($workspace.directory)/$path" }
                }
            })
        if ($rewritten.Count) { $problems.Add("The apply changed files of the code: $($rewritten -join ', ').") }
        $env:NUGET_PACKAGES = [IO.Path]::Combine($run, 'nuget-packages')
        $build = Build-GeneratedWorkspace -Root $copy -Workspaces $workspaces
        if (-not $build.Built) { $problems.Add("dotnet build $($build.Solution) failed after the code was changed and generated again:`n$($build.Log -join "`n")") }

        # 6. The designs as another tool reads them, read back unchanged.
        $exported = [IO.Path]::Combine($run, 'exported')
        $null = Invoke-RacDesign -Rac $rac -Arguments 'derive', $manifest, '--out', $exported
        if (-not (Test-Path -LiteralPath ([IO.Path]::Combine($exported, '.rac-uml.json')))) { $problems.Add('rac design derive --out wrote no .rac-uml.json beside the UML files.') }
        $uml = Invoke-RacDesign -Rac $rac -Arguments 'inspect', $manifest, '--from', 'uml', '--plan', 'Orders', '--in', $exported -Expect 0, 1, 2, 3
        if ($uml.Answer.status -ne 'clean') { $problems.Add("rac design inspect --from uml says '$($uml.Answer.status)' about an export that nobody changed.") }

        # 7. The system renames a field that the code of Orders uses, and the patch follows it.
        $coordinator = [IO.Path]::Combine($copy, 'Orders.CSharp', 'Orders.CSharp', 'OrderCoordinator.cs')
        $request = [IO.Path]::Combine($copy, 'Contracts.CSharp', 'Contracts.CSharp', 'RequestPayment.cs')
        Edit-TextOnce -Path $coordinator -Old '    public bool PaymentRetry' -New "    private static string LastAttempt(Contracts.CSharp.RequestPayment request) => request.Attempt;`n`n    public bool PaymentRetry"
        Edit-TextOnce -Path $messages -Old 'attribute attempt : String {' -New 'attribute tryCount : String {'
        Rename-PayloadField -Models ([IO.Path]::Combine($copy, 'models')) -Message 'RequestPayment' -Old 'attempt' -New 'tryCount'
        $renamed = Invoke-RacDesign -Rac $rac -Arguments 'derive', $manifest -Expect 1
        $null = Invoke-RacDesign -Rac $rac -Arguments 'apply', $manifest, '--proposal', $renamed.Answer.token
        $behind = Invoke-RacDesign -Rac $rac -Arguments $inspect -Expect 0, 1, 2, 3
        $behindShown = @(Get-InspectionFinding $behind)
        if ("$behindShown" -ne 'out-of-sync RequestPayment.Attempt') { $problems.Add("After the system renamed the field, rac design inspect finds '$($behindShown -join "', '")', not one out-of-sync RequestPayment.Attempt.") }
        $patch = Invoke-RacDesign -Rac $rac -Arguments 'patch', $manifest, '--plan', 'Orders' -Expect 0, 1, 2, 3
        $patched = @($patch.Answer.patched | ForEach-Object { "$($_.subject): $($_.fix)" })
        $patchedFiles = @($patch.Answer.files | ForEach-Object { "$($_.action) $($_.path)" })
        if ($patch.ExitCode -ne 1 -or -not $patch.Answer.token -or $patched.Count -ne 1) { $problems.Add("rac design patch exited with $($patch.ExitCode) and patches '$($patched -join "', '")', not the one field: $($patch.Answer.message)") }
        else {
            $applied = Invoke-RacDesign -Rac $rac -Arguments 'apply', $manifest, '--proposal', $patch.Answer.token -Expect 0, 1, 2, 3
            if ($applied.ExitCode -ne 0) { $problems.Add("rac design apply of the patch exited with $($applied.ExitCode): $($applied.Answer.message)") }
        }
        if (-not [IO.File]::ReadAllText($request).Contains('string TryCount') -or -not [IO.File]::ReadAllText($coordinator).Contains('request.TryCount;')) {
            $problems.Add('The patch did not rename the field of RequestPayment and its use in OrderCoordinator.')
        }
        $followed = Invoke-RacDesign -Rac $rac -Arguments $inspect -Expect 0, 1, 2, 3
        if ($followed.Answer.status -ne 'clean') { $problems.Add("After the patch, rac design inspect says '$($followed.Answer.status)': $((Get-InspectionFinding $followed) -join '; ')") }
        $repatched = Invoke-Regeneration -Rac $rac -Generate $generate -Manifest $manifest
        foreach ($problem in $repatched.Problems) { $problems.Add($problem) }
        # Contracts is packed again with the same version: a cache of its own restores it, as a new version would be.
        $env:NUGET_PACKAGES = [IO.Path]::Combine($run, 'nuget-packages-patched')
        $rebuilt = Build-GeneratedWorkspace -Root $copy -Workspaces $workspaces
        if (-not $rebuilt.Built) { $problems.Add("dotnet build $($rebuilt.Solution) failed after the patch:`n$($rebuilt.Log -join "`n")") }

        $result = [pscustomobject]@{
            Folder    = if ($Keep) { $copy } else { $null }
            Built     = $build.Built
            Findings  = $shown
            Impact    = @(if ($shared) { $shared.impact })
            Edits     = @($inspection.Answer.edits | ForEach-Object { "$($_.path)($($_.line),$($_.column)): $($_.before) -> $($_.after)" })
            Written   = $written
            Rewritten = $rewritten
            Generated = $regenerated.Updated
            Patched   = $patched
            Patch     = $patchedFiles
            Rebuilt   = $rebuilt.Built
            Problems  = @($problems)
        }
    }
    finally {
        $env:NUGET_PACKAGES = $packagesBefore
        if (-not $Keep) { Remove-Item -LiteralPath $run -Recurse -Force -ErrorAction SilentlyContinue }
    }
    if ($problems.Count -and -not $PassThru) { throw "The inspection of changed C# does not behave as the reverse direction must:`n$($problems -join "`n")" }
    $result
}

Export-ModuleMember -Function 'Edit-TextOnce', 'Test-ProductInspection', 'Test-DesignInspection'
