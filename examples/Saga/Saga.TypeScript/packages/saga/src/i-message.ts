import type { ICommand } from "./i-command.ts";
import type { IEvent } from "./i-event.ts";

export type IMessage = ICommand | IEvent;
