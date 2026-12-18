import type { TypedResult } from "@rac-local/result";

import type { IBuilder } from "./i-builder.ts";
import { Reference } from "./reference.ts";

export interface IResultBuilder<
  TResult,
  TError extends Error,
> extends IBuilder {
  buildResultAsync(
    cancellationToken?: AbortSignal,
  ): Promise<TypedResult<TResult, TError>>;
  resultReference(): Reference<TypedResult<TResult, TError>>;
}
