library package Rac {
    doc /* What RaC reads in a system model besides the language itself: the persistent identity of an element, how
         * the software that an action is allocated to realizes it, and what RaC.Sdk says of a requirement besides its
         * text. These names are RaC's, not OMG's. */

    private import ScalarValues::String;

    metadata def Id {
        doc /* The persistent ID of the annotated element. Its name can change, its ID cannot. */
        attribute id : String;
    }

    metadata def Call {
        doc /* The software that the annotated action is allocated to realizes it as an operation that a caller waits for. */
        attribute operation : String [0..1] {
            doc /* The qualified ID of the RaC operation that the software binds, such as SAGA:OP-HANDLE. */
        }
    }

    metadata def Message {
        doc /* The software that the annotated action is allocated to realizes it as the handler of the messages of a flow. */
        attribute flowId : String {
            doc /* The persistent ID of the flow that delivers the messages. */
        }
    }

    // ---- What RaC.Sdk says of a requirement: the same names, so that a requirement in SysML and one in C# say it alike ----

    enum def Kind {
        doc /* What a requirement asks for. */
        enum Functional;
        enum Quality;
        enum Constraint;
        enum Interface;
    }

    enum def Quality {
        doc /* The quality that a quality requirement is about. */
        enum Performance;
        enum Reliability;
        enum Security;
        enum Usability;
        enum Maintainability;
        enum Availability;
    }

    enum def Level {
        doc /* The level that a requirement is written at. */
        enum Business;
        enum Stakeholder;
        enum System;
        enum Software;
        enum Component;
    }

    enum def Priority {
        doc /* How much a requirement matters: must, should, could, or will not this time. */
        enum Must;
        enum Should;
        enum Could;
        enum Wont;
    }

    enum def Lifecycle {
        doc /* Where a requirement stands. */
        enum Active;
        enum Proposed;
        enum Deprecated;
        enum Retired;
    }

    metadata def Requirement {
        doc /* What RaC.Sdk says of the annotated requirement besides its text, such as
             * @Requirement { kind = Kind::Functional; priority = Priority::Could; }. Each attribute is optional, and a
             * ReqIF file carries each one as an attribute of the same name. */
        attribute kind : Kind [0..1];
        attribute quality : Quality [0..1];
        attribute level : Level [0..1];
        attribute priority : Priority [0..1];
        attribute status : Lifecycle [0..1];
        attribute version : String [0..1];
        attribute rationale : String [0..1] {
            doc /* Why the requirement exists: the Why of its Intent in C#. */
        }
    }
}
