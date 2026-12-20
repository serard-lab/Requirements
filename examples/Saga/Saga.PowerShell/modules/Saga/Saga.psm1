# The PowerShell types of Saga. Its other types are C#, in Types/, which Saga.Types.psm1 loads first.
using namespace Saga.PowerShell

# A single in-memory order session. The caller serializes delivery for each order.
class OrderSaga {
    hidden [OrderContext] $Context
    hidden [string] $OrderId
    hidden [bool] $Reserved
    hidden [int] $Attempt
    hidden [bool] $Releasing
    hidden [bool] $Cancelled

    OrderSaga([OrderContext] $context) {
        $this.Init($context)
    }

    # C# chains this constructor to the other with this(...), which PowerShell does not have: both call Init.
    OrderSaga([string] $orderId, [bool] $retryEnabled) {
        $this.Init([OrderContext]::new($orderId, $retryEnabled))
    }

    hidden [void] Init([OrderContext] $context) {
        $this.Context = $context
        $this.OrderId = $context.OrderId
    }

    # SAGA:OP-HANDLE
    #
    # C#'s switch on the type of the event, with guards: each case is a script block that tests the type with -is,
    # then the guards. Its action changes the state, and return leaves the method, so no other case runs. -ceq
    # compares the order IDs with their case, as C#'s == does, where -eq would ignore it.
    [IMessage] Handle([IEvent] $message) {
        switch ($message) {
            {
                $_ -is [OrderPlaced] -and
                $_.OrderId -ceq $this.OrderId -and
                -not $this.Reserved
            } {
                $this.Reserved = $true
                return [ReserveStock]::new($this.OrderId)
            }
            {
                $_ -is [StockReserved] -and
                $_.OrderId -ceq $this.OrderId -and
                $this.Reserved -and
                $this.Attempt -eq 0
            } {
                $this.Attempt = 1
                return [RequestPayment]::new($this.OrderId, $this.Attempt)
            }
            {
                $_ -is [PaymentRejected] -and
                $_.OrderId -ceq $this.OrderId -and
                $this.Attempt -gt 0 -and
                $_.Attempt -eq $this.Attempt -and
                -not $this.Releasing
            } {
                if ($this.Context.PaymentRetry -and $this.Attempt -eq 1) {
                    $this.Attempt++
                    return [RequestPayment]::new($this.OrderId, $this.Attempt)
                }
                $this.Releasing = $true
                return [ReleaseStock]::new($this.OrderId)
            }
            {
                $_ -is [StockReleased] -and
                $_.OrderId -ceq $this.OrderId -and
                $this.Releasing -and
                -not $this.Cancelled
            } {
                $this.Cancelled = $true
                return [OrderCancelled]::new($this.OrderId)
            }
        }
        return $null
    }
}
