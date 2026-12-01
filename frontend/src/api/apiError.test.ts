import { AxiosError, AxiosHeaders } from 'axios';
import { describe, expect, it } from 'vitest';
import { ApiError, toFormField } from './apiError';

function axiosError(status: number, data: unknown) {
  const config = { headers: new AxiosHeaders() };
  return new AxiosError('fail', 'ERR', config, null, { status, statusText: '', data, headers: {}, config });
}

describe('ApiError', () => {
  it('uses the ProblemDetails detail as message', () => {
    const error = ApiError.from(axiosError(409, { title: 'Conflict.', detail: 'No copies of this book are currently available.', correlationId: 'abc' }));

    expect(error.status).toBe(409);
    expect(error.message).toBe('No copies of this book are currently available.');
    expect(error.correlationId).toBe('abc');
  });

  it('exposes validation errors per field', () => {
    const error = ApiError.from(axiosError(400, { title: 'One or more validation errors occurred.', errors: { Email: ['Email is invalid.'] } }));

    expect(error.fieldErrors).toEqual({ Email: ['Email is invalid.'] });
    expect(error.message).toBe('Email is invalid.');
  });

  it('explains network failures and rate limiting', () => {
    expect(ApiError.from(new AxiosError('Network Error')).message).toMatch(/cannot reach the server/i);
    expect(ApiError.from(axiosError(429, '')).message).toMatch(/too many attempts/i);
  });

  it('maps PascalCase server fields to camelCase form fields', () => {
    expect(toFormField('PublisherId')).toBe('publisherId');
  });
});
