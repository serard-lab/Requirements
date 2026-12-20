# The classes that the criteria build, as Builder.Targets.cs of the specification has them. The Builder attribute marks
# them, and Update-Builder writes their builders in Targets.Builders.g.psm1. Their properties may be null, because a
# builder may leave any of them unset; a hidden property is not the builder's.
using namespace Builder.PowerShell
using namespace System.Collections.Generic

# Made with its constructor without arguments, then its properties: the default.
[Builder()]
class Product {
    [string] $Name
    [Nullable[int]] $Price
    [List[string]] $Tags
    [Dictionary[string, int]] $Scores
}

# An item of an order, which has a builder of its own.
[Builder()]
class OrderLine {
    [string] $Sku
    [Nullable[int]] $Quantity
}

# Collections of a marked class: the builder builds their items.
[Builder()]
class Order {
    [List[OrderLine]] $Lines
    [Dictionary[string, OrderLine]] $Extras
}

# Made with its constructor, which takes the properties in their order.
[Builder(Instantiation = 'ctor')]
class Point {
    [Nullable[int]] $X
    [Nullable[int]] $Y
    hidden [bool] $MadeByConstructor

    Point([Nullable[int]] $x, [Nullable[int]] $y) {
        $this.X = $x
        $this.Y = $y
        $this.MadeByConstructor = $true
    }
}

# Made with its factory, which takes the properties in their order. PowerShell has no private constructor, so the
# class keeps its public one.
[Builder(Instantiation = 'factory:Of')]
class Money {
    [Nullable[decimal]] $Amount
    [string] $Currency
    hidden [bool] $MadeByFactory

    static [Money] Of([Nullable[decimal]] $amount, [string] $currency) {
        $money = [Money]::new()
        $money.Amount = $amount
        $money.Currency = $currency
        $money.MadeByFactory = $true
        return $money
    }
}

# Made by a subclass of its builder, such as UpperLabelBuilder.
[Builder(Instantiation = 'custom')]
class Label {
    [string] $Text
}

# Built in typed mode: a failure is an InvalidOperationException. A subclass of its builder, such as
# StrictAccountBuilder, makes it.
[Builder(Exception = [InvalidOperationException])]
class Account {
    [string] $Owner
}
