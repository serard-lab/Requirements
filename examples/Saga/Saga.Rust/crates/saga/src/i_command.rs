use crate::ReleaseStock;
use crate::RequestPayment;
use crate::ReserveStock;

#[derive(Debug, Clone, PartialEq)]
pub enum ICommand {
    ReleaseStock(ReleaseStock),
    RequestPayment(RequestPayment),
    ReserveStock(ReserveStock),
}

impl From<ReleaseStock> for ICommand {
    fn from(value: ReleaseStock) -> Self {
        Self::ReleaseStock(value)
    }
}

impl From<RequestPayment> for ICommand {
    fn from(value: RequestPayment) -> Self {
        Self::RequestPayment(value)
    }
}

impl From<ReserveStock> for ICommand {
    fn from(value: ReserveStock) -> Self {
        Self::ReserveStock(value)
    }
}
