use crate::ICommand;
use crate::IEvent;

#[derive(Debug, Clone, PartialEq)]
pub enum IMessage {
    ICommand(ICommand),
    IEvent(IEvent),
}

impl From<ICommand> for IMessage {
    fn from(value: ICommand) -> Self {
        Self::ICommand(value)
    }
}

impl From<IEvent> for IMessage {
    fn from(value: IEvent) -> Self {
        Self::IEvent(value)
    }
}
