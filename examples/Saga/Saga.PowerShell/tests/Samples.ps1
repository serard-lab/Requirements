# What the tests of the criteria share, as the specification's OrderFixture. Each test dot-sources this file in its
# BeforeAll. The using module of a test file does not reach the functions of a file that it dot-sources, so this file
# has its own.
#
# The messages are C# records, so -eq and Should -Be compare an answer with the message that a test expects by value,
# as C# does. Their names are written in full, because a using namespace of a test file does not reach its It blocks.
using module Saga

# The order of every check.
$Order = 'O42'

# The scopes of the specification: the retry switch off, "direct", and on, "retry". A check of a feature that the
# switch controls, or that requires one of its states, runs in the scopes where it applies.
$Scopes = @($false, $true)

function New-OrderSaga {
    # A new saga for the order, with the retry switch of the scope.
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseShouldProcessForStateChangingFunctions', '', Justification = 'It makes an object, and changes nothing else.')]
    [OutputType([OrderSaga])]
    param([Parameter(Mandatory)][bool] $Retry)
    [OrderSaga]::new([Saga.PowerShell.OrderContext]::new($Order, $Retry))
}

function New-SagaAwaitingPayment {
    # A saga whose stock is reserved, and which waits for its first payment.
    [Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSUseShouldProcessForStateChangingFunctions', '', Justification = 'It makes an object, and changes nothing else.')]
    [OutputType([OrderSaga])]
    param([Parameter(Mandatory)][bool] $Retry)
    $saga = New-OrderSaga -Retry $Retry
    $null = $saga.Handle([Saga.PowerShell.OrderPlaced]::new($Order, 'E1'))
    $null = $saga.Handle([Saga.PowerShell.StockReserved]::new($Order, 'E2'))
    $saga
}
