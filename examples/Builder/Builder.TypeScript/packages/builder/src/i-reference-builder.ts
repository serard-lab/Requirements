import type { ValidatedResult } from "@rac-local/result";

import type { IBuilder } from "./i-builder.ts";
import { Reference } from "./reference.ts";
import { VisitedObjects } from "./visited-objects.ts";

export interface IReferenceBuilder<TClass> extends IBuilder {
  buildAsync(
    visitedObjects?: VisitedObjects | undefined,
    cancellationToken?: AbortSignal,
  ): Promise<ValidatedResult<Reference<TClass>>>;
  reference(): Reference<TClass>;
}
