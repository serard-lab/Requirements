use crate::Closed;

#[derive(Debug, Clone, PartialEq)]
pub enum IEvent {
    Closed(Closed),
}

impl From<Closed> for IEvent {
    fn from(value: Closed) -> Self {
        Self::Closed(value)
    }
}
