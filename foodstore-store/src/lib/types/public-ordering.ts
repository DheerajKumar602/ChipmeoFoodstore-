export type PublicOrderChannel = 'kiosk' | 'table_qr';
export type PublicOrderFulfillment = 'table_service' | 'counter_eat_in' | 'takeaway';
export type PublicOrderPayment = 'digital' | 'pay_at_counter';

export interface PublicMenuItem {
	id: string;
	categoryId?: string;
	categoryName?: string;
	name: string;
	description?: string;
	price: number;
	imageUrl?: string;
	addons?: PublicAddon[];
}

export interface PublicAddon {
	id: string;
	name: string;
	price: number;
}
export interface PublicCombo {
	id: string;
	name: string;
	description?: string;
	imageUrl?: string;
	comboPrice: number;
}

export interface PublicOrderingContext {
	organizationName: string;
	branchName: string;
	address?: string;
	currency: string;
	channel: PublicOrderChannel;
	sourceName?: string;
	digitalPaymentEnabled: boolean;
	counterPaymentEnabled: boolean;
	expiryMinutes: number;
	fulfillmentTypes: PublicOrderFulfillment[];
	menuItems: PublicMenuItem[];
	combos: PublicCombo[];
	addons: PublicAddon[];
}

export interface PublicCartItem {
	key: string;
	kind: 'menu' | 'combo';
	id: string;
	name: string;
	imageUrl?: string;
	unitPrice: number;
	quantity: number;
	note?: string;
	addons: PublicAddon[];
}

export interface PublicOrderCreated {
	id: string;
	orderCode: string;
	status: string;
	subtotalAmount: number;
	discountAmount: number;
	vatAmount: number;
	totalAmount: number;
	currency: string;
	accessToken: string;
	expiresAt: string;
	fulfillmentType: PublicOrderFulfillment;
	paymentSelection: PublicOrderPayment;
}

export interface PublicOrderStatus extends Omit<PublicOrderCreated, 'accessToken'> {
	customerStatus: string;
	sourceName?: string;
	guestName: string;
	guestPhone: string;
	createdAt: string;
	paidAt?: string;
	items: Array<{ id: string; menuItemName: string; quantity: number; totalPrice: number }>;
}

export interface PublicPaymentIntent {
	intent: {
		id: string;
		status: string;
		checkoutId?: string;
		failureReason?: string;
		expiresAt?: string;
	};
	orderCode: string;
}
