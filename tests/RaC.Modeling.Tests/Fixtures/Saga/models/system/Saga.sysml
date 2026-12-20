package Saga {
    doc /* The order system: a coordinator that decides what follows a rejected payment, a payment adapter, and an
         * inventory that another team runs. It exists only as this model: no program was written before it. */

    private import ScalarValues::*;
    private import Rac::*;
    public import SagaMessages::*;

    // ---- What the parts exchange ----

    port def PaymentPort {
        @Id { id = "port-def-payment"; }
        out item request : RequestPayment { @Id { id = "payment-port-request"; } }
        in item rejected : PaymentRejected { @Id { id = "payment-port-rejected"; } }
    }

    port def StockPort {
        @Id { id = "port-def-stock"; }
        out item release : ReleaseStock { @Id { id = "stock-port-release"; } }
    }

    // ---- The parts ----

    part def OrderCoordinator {
        @Id { id = "def-order-coordinator"; }
        attribute paymentRetry : Boolean {
            doc /* Whether a first rejection is retried before it is final. */
            @Id { id = "order-coordinator-payment-retry"; }
        }
        port payment : PaymentPort { @Id { id = "order-coordinator-payment"; } }
        port stock : StockPort { @Id { id = "order-coordinator-stock"; } }
    }

    part def PaymentAdapter {
        @Id { id = "def-payment-adapter"; }
        port orders : ~PaymentPort { @Id { id = "payment-adapter-orders"; } }
    }

    part def Inventory {
        @Id { id = "def-inventory"; }
        port orders : ~StockPort { @Id { id = "inventory-orders"; } }
    }

    // ---- What the system does ----

    enum def RejectionOutcome {
        doc /* What became of a rejection. */
        @Id { id = "enum-rejection-outcome"; }
        enum retried { @Id { id = "rejection-outcome-retried"; } doc /* The payment was requested again. */ }
        enum released { @Id { id = "rejection-outcome-released"; } doc /* The rejection was final, and the stock was released. */ }
        enum ignored { @Id { id = "rejection-outcome-ignored"; } doc /* The rejection was not about the current attempt. */ }
    }

    action def HandlePaymentRejection {
        @Id { id = "def-handle-payment-rejection"; }
        in rejection : PaymentRejected { @Id { id = "handle-payment-rejection-rejection"; } }
        out outcome : RejectionOutcome { @Id { id = "handle-payment-rejection-outcome"; } }
    }

    action def ProcessPayment {
        @Id { id = "def-process-payment"; }
        in request : RequestPayment;
    }

    action def ReleaseReservedStock {
        @Id { id = "def-release-reserved-stock"; }
        in release : ReleaseStock;
    }

    // ---- The system ----

    part def OrderSystem {
        @Id { id = "def-order-system"; }

        part orders : OrderCoordinator { @Id { id = "part-orders"; } }
        part payments : PaymentAdapter { @Id { id = "part-payments"; } }
        part inventory : Inventory { @Id { id = "part-inventory"; } }

        flow requestPayment of RequestPayment from orders.payment.request to payments.orders.request {
            @Id { id = "flow-request-payment"; }
        }
        flow paymentRejected of PaymentRejected from payments.orders.rejected to orders.payment.rejected {
            @Id { id = "flow-payment-rejected"; }
        }
        flow releaseStock of ReleaseStock from orders.stock.release to inventory.orders.release {
            @Id { id = "flow-release-stock"; }
        }

        action handlePaymentRejection : HandlePaymentRejection {
            doc /* Retries the first rejection once when retry is enabled, releases the stock when a rejection is final,
                 * and ignores a rejection of an earlier attempt. */
            @Id { id = "action-handle-payment-rejection"; }
            @Call { operation = "SAGA:OP-HANDLE"; }
        }

        action processPayment : ProcessPayment {
            doc /* Charges the order, and reports a rejection with the attempt that it is about. */
            @Id { id = "action-process-payment"; }
            @Message { flowId = "flow-request-payment"; }
        }

        action releaseReservedStock : ReleaseReservedStock {
            @Id { id = "action-release-reserved-stock"; }
            @Message { flowId = "flow-release-stock"; }
        }

        allocate handlePaymentRejection to orders;
        allocate processPayment to payments;
        allocate releaseReservedStock to inventory;

        satisfy retryRejectedPaymentOnce by handlePaymentRejection;
    }

    // ---- What is required of it ----

    requirement <'REQ-006'> retryRejectedPaymentOnce {
        doc /* Where payment retry is enabled, the system shall retry once before treating rejection as final. */
        @Id { id = "SAGA:REQ-006"; }
        @Requirement { kind = Kind::Functional; level = Level::Software; priority = Priority::Could; }
        subject system : OrderSystem;
    }

    verification <'AC-RETRY-001'> retryOnlyOnce {
        doc /* The first rejection is delivered twice with retry enabled: one retry, and no release or cancellation. */
        @Id { id = "SAGA:AC-RETRY-001"; }
        subject system : OrderSystem;
        objective {
            verify retryRejectedPaymentOnce;
        }
    }
}
