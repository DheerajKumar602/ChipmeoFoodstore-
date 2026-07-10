import { API_BASE_URL, API_HOST_URL } from '$lib/config/index.js';
import type {
	PublicOrderCreated,
	PublicOrderStatus,
	PublicOrderingContext,
	PublicPaymentIntent
} from '$lib/types/public-ordering.js';

async function request<T>(url: string, options: RequestInit = {}): Promise<T> {
	const response = await fetch(url, {
		...options,
		headers: { 'Content-Type': 'application/json', ...options.headers }
	});
	const body = response.status === 204 ? undefined : await response.json().catch(() => undefined);
	if (!response.ok) throw new Error(body?.error?.message || 'Unable to complete your request.');
	return (body?.data ?? body) as T;
}

function root(organizationSlug: string, branchCode: string) {
	return `${API_BASE_URL}/api/public-ordering/${encodeURIComponent(organizationSlug)}/${encodeURIComponent(branchCode)}`;
}

export const publicOrderingApi = {
	context: (organizationSlug: string, branchCode: string, entryToken: string) =>
		request<PublicOrderingContext>(
			`${root(organizationSlug, branchCode)}/context?entryToken=${encodeURIComponent(entryToken)}`
		),
	createOrder: (
		organizationSlug: string,
		branchCode: string,
		entryToken: string,
		payload: unknown,
		idempotencyKey: string,
		customerToken?: string
	) =>
		request<PublicOrderCreated>(
			`${root(organizationSlug, branchCode)}/orders?entryToken=${encodeURIComponent(entryToken)}`,
			{
				method: 'POST',
				body: JSON.stringify(payload),
				headers: {
					'Idempotency-Key': idempotencyKey,
					...(customerToken ? { Authorization: `Bearer ${customerToken}` } : {})
				}
			}
		),
	status: (organizationSlug: string, branchCode: string, orderCode: string, accessToken: string) =>
		request<PublicOrderStatus>(
			`${root(organizationSlug, branchCode)}/orders/${encodeURIComponent(orderCode)}`,
			{ headers: { 'X-Order-Token': accessToken } }
		),
	createPayment: (
		organizationSlug: string,
		branchCode: string,
		orderCode: string,
		accessToken: string,
		idempotencyKey: string
	) =>
		request<PublicPaymentIntent>(
			`${root(organizationSlug, branchCode)}/orders/${encodeURIComponent(orderCode)}/payment-intents`,
			{
				method: 'POST',
				headers: { 'X-Order-Token': accessToken, 'Idempotency-Key': idempotencyKey }
			}
		),
	login: (username: string, password: string) =>
		request<{ customer: { name: string; phone?: string; loyaltyPoints: number }; token: string }>(
			`${API_BASE_URL}/api/customers/login`,
			{
				method: 'POST',
				body: JSON.stringify({ username, password })
			}
		),
	register: (payload: {
		name: string;
		username: string;
		email: string;
		password: string;
		phone: string;
	}) =>
		request<{ name: string; phone?: string }>(`${API_BASE_URL}/api/customers/register`, {
			method: 'POST',
			body: JSON.stringify(payload)
		}),
	hubUrl: `${API_HOST_URL}/hubs/customer-orders`
};
