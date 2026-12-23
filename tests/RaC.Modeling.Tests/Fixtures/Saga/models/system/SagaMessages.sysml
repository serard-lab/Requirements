package SagaMessages {
    doc /* The messages that the programs of the order system exchange. */

    private import ScalarValues::*;
    private import Rac::*;

    item def RequestPayment {
        doc /* Asks the payment provider to charge an order. */
        @Id { id = "item-request-payment"; }
        attribute orderId : String { @Id { id = "request-payment-order-id"; } }
        attribute attempt : Integer {
            doc /* 1 for the first request of an order, 2 for its retry. */
            @Id { id = "request-payment-attempt"; }
        }
    }

    item def PaymentRejected {
        doc /* Reports that the payment provider refused one attempt. */
        @Id { id = "item-payment-rejected"; }
        attribute orderId : String { @Id { id = "payment-rejected-order-id"; } }
        attribute eventId : String { @Id { id = "payment-rejected-event-id"; } }
        attribute attempt : Integer {
            doc /* The attempt that was refused. */
            @Id { id = "payment-rejected-attempt"; }
        }
    }

    item def ReleaseStock {
        doc /* Asks the inventory to free the stock that an order reserved. */
        @Id { id = "item-release-stock"; }
        attribute orderId : String { @Id { id = "release-stock-order-id"; } }
    }
}
