from .i_command import ICommand
from .i_event import IEvent

type IMessage = ICommand | IEvent
