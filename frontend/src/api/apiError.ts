import axios from 'axios';

/** RFC 7807 ProblemDetails as produced by the ASP.NET Core API. */
interface ProblemDetails {
  title?: string;
  detail?: string;
  status?: number;
  errors?: Record<string, string[]>;
  traceId?: string;
  correlationId?: string;
}

/**
 * The ONE error type the UI deals with. Every failed request (network, 4xx, 5xx) is normalised into it,
 * so components never parse HTTP responses themselves.
 */
export class ApiError extends Error {
  readonly status: number;
  readonly fieldErrors: Record<string, string[]>;
  readonly correlationId?: string;

  constructor(message: string, status: number, fieldErrors: Record<string, string[]> = {}, correlationId?: string) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
    this.fieldErrors = fieldErrors;
    this.correlationId = correlationId;
  }

  static from(error: unknown): ApiError {
    if (error instanceof ApiError) return error;
    if (axios.isAxiosError(error)) {
      if (!error.response) {
        return new ApiError('Cannot reach the server. Check your connection and try again.', 0);
      }
      const problem = (error.response.data ?? {}) as ProblemDetails;
      const status = error.response.status;
      const message =
        status === 429
          ? 'Too many attempts. Please wait a minute and try again.'
          : (problem.errors ? firstFieldError(problem.errors) : undefined) ??
            problem.detail ??
            problem.title ??
            `Request failed (${status}).`;
      return new ApiError(message, status, problem.errors ?? {}, problem.correlationId);
    }
    return new ApiError(error instanceof Error ? error.message : 'Unexpected error.', 0);
  }
}

function firstFieldError(errors: Record<string, string[]>): string | undefined {
  return Object.values(errors).flat()[0];
}

/** Server field names are PascalCase ("Email", "AuthorIds"); form fields are camelCase. */
export function toFormField(serverField: string): string {
  return serverField.length === 0 ? serverField : serverField[0]!.toLowerCase() + serverField.slice(1);
}
