standard library package ScalarValues {
    doc /* The names of the OMG standard library's ScalarValues package that RaC resolves, and how they specialize each
         * other. RaC wrote this file: it is not the library, which says more. scripts/Test-ModelInterchange.ps1 checks
         * with an independent tool, which holds the library, that a model resolves the same names there. */

    attribute def ScalarValue;
    attribute def Boolean :> ScalarValue;
    attribute def String :> ScalarValue;
    attribute def NumericalValue :> ScalarValue;
    attribute def Number :> NumericalValue;
    attribute def Complex :> Number;
    attribute def Real :> Complex;
    attribute def Rational :> Real;
    attribute def Integer :> Rational;
    attribute def Natural :> Integer;
    attribute def Positive :> Natural;
}
