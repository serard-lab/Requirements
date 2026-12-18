use crate::IEvent;
use crate::Node;

#[derive(Debug, Clone, PartialEq)]
pub enum IMessage {
    IEvent(IEvent),
    Node(Node),
}

impl From<IEvent> for IMessage {
    fn from(value: IEvent) -> Self {
        Self::IEvent(value)
    }
}

impl From<Node> for IMessage {
    fn from(value: Node) -> Self {
        Self::Node(value)
    }
}
