<script lang="ts">
	import { onDestroy, onMount } from 'svelte';
	import { page } from '$app/stores';
	import * as signalR from '@microsoft/signalr';
	import { publicOrderingApi } from '$lib/api/public-ordering.js';
	import type {
		PublicAddon,
		PublicCartItem,
		PublicOrderCreated,
		PublicOrderFulfillment,
		PublicOrderPayment,
		PublicOrderStatus,
		PublicOrderingContext
	} from '$lib/types/public-ordering.js';

	let context = $state<PublicOrderingContext | null>(null);
	let loading = $state(true);
	let busy = $state(false);
	let error = $state('');
	let step = $state<'menu' | 'checkout' | 'tracking'>('menu');
	let category = $state('All');
	let search = $state('');
	let cart = $state<PublicCartItem[]>([]);
	let selected = $state<{
		kind: 'menu' | 'combo';
		id: string;
		name: string;
		description?: string;
		imageUrl?: string;
		price: number;
		availableAddons: PublicAddon[];
	} | null>(null);
	let selectedAddonIds = $state<string[]>([]);
	let selectedNote = $state('');
	let selectedQuantity = $state(1);
	let guestName = $state('');
	let guestPhone = $state('');
	let orderNote = $state('');
	let discountCode = $state('');
	let fulfillment = $state<PublicOrderFulfillment>('takeaway');
	let payment = $state<PublicOrderPayment>('pay_at_counter');
	let order = $state<PublicOrderCreated | null>(null);
	let orderStatus = $state<PublicOrderStatus | null>(null);
	let paymentMessage = $state('');
	let accountOpen = $state(false);
	let accountMode = $state<'login' | 'register'>('login');
	let username = $state('');
	let email = $state('');
	let password = $state('');
	let customerToken = $state('');
	let loyaltyPoints = $state<number | null>(null);
	let connection: signalR.HubConnection | null = null;
	let pollTimer: ReturnType<typeof setInterval> | undefined;
	let idleTimer: ReturnType<typeof setTimeout> | undefined;
	let completionTimer: ReturnType<typeof setTimeout> | undefined;

	const organizationSlug = $derived($page.params.organizationSlug ?? '');
	const branchCode = $derived($page.params.branchCode ?? '');
	const entryToken = $derived($page.url.searchParams.get('entry') ?? '');
	const storageKey = $derived(
		`foodstore-order:${organizationSlug}:${branchCode}:${entryToken.slice(0, 12)}`
	);
	const categories = $derived([
		'All',
		...new Set((context?.menuItems ?? []).map((item) => item.categoryName || 'Menu'))
	]);
	const products = $derived(
		[
			...(context?.menuItems ?? []).map((item) => ({
				kind: 'menu' as const,
				id: item.id,
				name: item.name,
				description: item.description,
				imageUrl: item.imageUrl,
				price: item.price,
				categoryName: item.categoryName || 'Menu',
				availableAddons: item.addons ?? context?.addons ?? []
			})),
			...(context?.combos ?? []).map((combo) => ({
				kind: 'combo' as const,
				id: combo.id,
				name: combo.name,
				description: combo.description,
				imageUrl: combo.imageUrl,
				price: combo.comboPrice,
				categoryName: 'Combos',
				availableAddons: []
			}))
		].filter(
			(item) =>
				(category === 'All' || item.categoryName === category) &&
				(!search ||
					`${item.name} ${item.description ?? ''}`.toLowerCase().includes(search.toLowerCase()))
		)
	);
	const itemCount = $derived(cart.reduce((sum, item) => sum + item.quantity, 0));
	const cartSubtotal = $derived(
		cart.reduce(
			(sum, item) =>
				sum +
				(item.unitPrice + item.addons.reduce((addonSum, addon) => addonSum + addon.price, 0)) *
					item.quantity,
			0
		)
	);

	function money(value: number) {
		return new Intl.NumberFormat('en', {
			style: 'currency',
			currency: context?.currency || 'KES',
			maximumFractionDigits: 0
		}).format(value);
	}

	function uuid() {
		return crypto.randomUUID?.() ?? `${Date.now()}-${Math.random().toString(16).slice(2)}`;
	}

	function openProduct(product: (typeof products)[number]) {
		selected = product;
		selectedAddonIds = [];
		selectedNote = '';
		selectedQuantity = 1;
	}

	function addSelected() {
		if (!selected) return;
		cart = [
			...cart,
			{
				key: uuid(),
				kind: selected.kind,
				id: selected.id,
				name: selected.name,
				imageUrl: selected.imageUrl,
				unitPrice: selected.price,
				quantity: selectedQuantity,
				note: selectedNote.trim() || undefined,
				addons: selected.availableAddons.filter((addon) => selectedAddonIds.includes(addon.id))
			}
		];
		selected = null;
	}

	function updateQuantity(key: string, delta: number) {
		cart = cart.flatMap((item) =>
			item.key === key
				? item.quantity + delta > 0
					? [{ ...item, quantity: item.quantity + delta }]
					: []
				: [item]
		);
	}

	function resetOrder() {
		cart = [];
		order = null;
		orderStatus = null;
		paymentMessage = '';
		step = 'menu';
		sessionStorage.removeItem(storageKey);
		void connection?.stop();
		connection = null;
	}

	function resetIdleTimer() {
		if (context?.channel !== 'kiosk' || step === 'tracking') return;
		clearTimeout(idleTimer);
		idleTimer = setTimeout(() => {
			cart = [];
			step = 'menu';
			selected = null;
		}, 90_000);
	}

	async function loadContext() {
		if (!entryToken) {
			error = 'This ordering link is missing its secure restaurant token.';
			loading = false;
			return;
		}
		try {
			context = await publicOrderingApi.context(organizationSlug, branchCode, entryToken);
			fulfillment = context.fulfillmentTypes[0];
			payment = context.counterPaymentEnabled ? 'pay_at_counter' : 'digital';
			const saved = sessionStorage.getItem(storageKey);
			if (saved) {
				const state = JSON.parse(saved);
				cart = state.cart ?? [];
				order = state.order ?? null;
				customerToken = state.customerToken ?? '';
				if (order) {
					step = 'tracking';
					await startTracking();
				}
			}
		} catch (exception) {
			error = exception instanceof Error ? exception.message : 'Ordering is currently unavailable.';
		} finally {
			loading = false;
		}
	}

	async function submitOrder() {
		error = '';
		if (!guestName.trim() || !guestPhone.trim()) {
			error = 'Please enter your name and phone number.';
			return;
		}
		if (!cart.length) {
			error = 'Your cart is empty.';
			return;
		}
		busy = true;
		try {
			const idempotencyKey = uuid();
			order = await publicOrderingApi.createOrder(
				organizationSlug,
				branchCode,
				entryToken,
				{
					fulfillmentType: fulfillment,
					paymentSelection: payment,
					guestName,
					guestPhone,
					note: orderNote || undefined,
					discountCode: discountCode || undefined,
					items: cart.map((item) => ({
						menuItemId: item.kind === 'menu' ? item.id : undefined,
						comboId: item.kind === 'combo' ? item.id : undefined,
						quantity: item.quantity,
						note: item.note,
						addons: item.addons.map((addon) => ({ addonId: addon.id, quantity: 1 }))
					}))
				},
				idempotencyKey,
				customerToken || undefined
			);
			step = 'tracking';
			if (payment === 'digital') {
				const result = await publicOrderingApi.createPayment(
					organizationSlug,
					branchCode,
					order.orderCode,
					order.accessToken,
					uuid()
				);
				paymentMessage = result.intent.checkoutId
					? 'A payment request has been sent to your phone. Confirm it to release the order to the kitchen.'
					: 'Payment started. Confirm it on your phone.';
			} else
				paymentMessage =
					'Show this order code at the counter. Your order reaches the kitchen after payment.';
			await startTracking();
		} catch (exception) {
			error = exception instanceof Error ? exception.message : 'Could not place the order.';
		} finally {
			busy = false;
		}
	}

	async function refreshStatus() {
		if (!order) return;
		try {
			orderStatus = await publicOrderingApi.status(
				organizationSlug,
				branchCode,
				order.orderCode,
				order.accessToken
			);
			if (
				['completed', 'cancelled'].includes(orderStatus.status) &&
				context?.channel === 'kiosk' &&
				!completionTimer
			)
				completionTimer = setTimeout(resetOrder, 20_000);
		} catch {
			/* polling retries transient failures */
		}
	}

	async function startTracking() {
		if (!order) return;
		await refreshStatus();
		clearInterval(pollTimer);
		pollTimer = setInterval(refreshStatus, 5_000);
		if (connection) return;
		connection = new signalR.HubConnectionBuilder()
			.withUrl(
				`${publicOrderingApi.hubUrl}?orderCode=${encodeURIComponent(order.orderCode)}&accessToken=${encodeURIComponent(order.accessToken)}`
			)
			.withAutomaticReconnect()
			.build();
		connection.on('ReceiveOrderUpdate', refreshStatus);
		connection.on('ReceivePaymentUpdate', refreshStatus);
		try {
			await connection.start();
		} catch {
			/* polling remains active */
		}
	}

	async function accountAction() {
		busy = true;
		error = '';
		try {
			if (accountMode === 'register') {
				await publicOrderingApi.register({
					name: guestName,
					username,
					email,
					password,
					phone: guestPhone
				});
			}
			const result = await publicOrderingApi.login(username, password);
			customerToken = result.token;
			guestName = result.customer.name || guestName;
			guestPhone = result.customer.phone || guestPhone;
			loyaltyPoints = result.customer.loyaltyPoints;
			accountOpen = false;
		} catch (exception) {
			error = exception instanceof Error ? exception.message : 'Account request failed.';
		} finally {
			busy = false;
		}
	}

	$effect(() => {
		if (typeof sessionStorage !== 'undefined' && entryToken)
			sessionStorage.setItem(storageKey, JSON.stringify({ cart, order, customerToken }));
	});

	onMount(() => {
		void loadContext();
		const activity = () => resetIdleTimer();
		window.addEventListener('pointerdown', activity);
		window.addEventListener('keydown', activity);
		resetIdleTimer();
		return () => {
			window.removeEventListener('pointerdown', activity);
			window.removeEventListener('keydown', activity);
		};
	});

	onDestroy(() => {
		clearInterval(pollTimer);
		clearTimeout(idleTimer);
		clearTimeout(completionTimer);
		void connection?.stop();
	});
</script>

<svelte:head>
	<title>{context ? `${context.branchName} · Order Foodstore` : 'Order · Foodstore'}</title>
	<meta name="description" content="Order directly from your table or restaurant kiosk." />
</svelte:head>

<div class="order-shell">
	<header class="topbar">
		<a
			class="brand"
			href={$page.url.pathname + $page.url.search}
			aria-label="Foodstore ordering home"
		>
			<span class="brand-mark">F</span><span>foodstore</span>
		</a>
		{#if context}
			<div class="location">
				<strong>{context.branchName}</strong><span
					>{context.sourceName ?? (context.channel === 'kiosk' ? 'Self-service kiosk' : '')}</span
				>
			</div>
		{/if}
		<button class="account-button" type="button" onclick={() => (accountOpen = true)}>
			{customerToken ? `${loyaltyPoints ?? 0} points` : 'Sign in'}
		</button>
	</header>

	{#if loading}
		<main class="state-panel">
			<div class="spinner"></div>
			<h1>Opening the menu…</h1>
		</main>
	{:else if error && !context}
		<main class="state-panel error-state">
			<span>!</span>
			<h1>Ordering link unavailable</h1>
			<p>{error}</p>
		</main>
	{:else if context && step === 'menu'}
		<main>
			<section class="hero-strip">
				<div>
					<span class="eyebrow"
						>{context.channel === 'table_qr'
							? `Ordering for ${context.sourceName}`
							: 'Order at your pace'}</span
					>
					<h1>What are you craving?</h1>
					<p>Made fresh and sent straight into the restaurant order flow.</p>
				</div>
				<div class="hero-orb" aria-hidden="true">🍜</div>
			</section>
			<section class="menu-wrap">
				<div class="menu-tools">
					<div class="categories" aria-label="Menu categories">
						{#each categories as item}
							<button class:active={category === item} onclick={() => (category = item)}
								>{item}</button
							>
						{/each}
					</div>
					<label class="search"
						><span>⌕</span><input bind:value={search} placeholder="Search the menu" /></label
					>
				</div>
				<div class="product-grid">
					{#each products as product}
						<button class="product-card" type="button" onclick={() => openProduct(product)}>
							<div class="product-image">
								{#if product.imageUrl}<img src={product.imageUrl} alt="" />{:else}<span>🍽️</span
									>{/if}
							</div>
							<div class="product-copy">
								<span class="product-category">{product.categoryName}</span>
								<h2>{product.name}</h2>
								<p>{product.description || 'Prepared fresh for your order.'}</p>
								<strong>{money(product.price)}</strong>
							</div>
							<span class="add-dot">+</span>
						</button>
					{/each}
				</div>
			</section>
		</main>
		{#if itemCount > 0}
			<button class="cart-bar" onclick={() => (step = 'checkout')}
				><span>{itemCount} {itemCount === 1 ? 'item' : 'items'}</span><strong
					>Review order · {money(cartSubtotal)}</strong
				></button
			>
		{/if}
	{:else if context && step === 'checkout'}
		<main class="checkout-layout">
			<section class="checkout-main">
				<button
					class="back"
					onclick={() => {
						step = 'menu';
						error = '';
					}}>← Back to menu</button
				>
				<h1>Review your order</h1>
				<div class="cart-list">
					{#each cart as item}
						<article class="cart-item">
							<div>
								<h2>{item.name}</h2>
								{#if item.addons.length}<p>
										{item.addons.map((addon) => addon.name).join(', ')}
									</p>{/if}{#if item.note}<p>“{item.note}”</p>{/if}<strong
									>{money(
										(item.unitPrice + item.addons.reduce((sum, addon) => sum + addon.price, 0)) *
											item.quantity
									)}</strong
								>
							</div>
							<div class="quantity">
								<button aria-label="Remove one" onclick={() => updateQuantity(item.key, -1)}
									>−</button
								><span>{item.quantity}</span><button
									aria-label="Add one"
									onclick={() => updateQuantity(item.key, 1)}>+</button
								>
							</div>
						</article>
					{/each}
				</div>
				<div class="form-card">
					<h2>How should we prepare it?</h2>
					<div class="choice-grid">
						{#each context.fulfillmentTypes as option}
							<button class:active={fulfillment === option} onclick={() => (fulfillment = option)}
								>{option === 'table_service'
									? `Serve at ${context.sourceName}`
									: option === 'counter_eat_in'
										? 'Eat in · collect at counter'
										: 'Take away'}</button
							>
						{/each}
					</div>
					<div class="field-grid">
						<label
							><span>Name</span><input
								bind:value={guestName}
								maxlength="100"
								autocomplete="name"
							/></label
						><label
							><span>Phone</span><input
								bind:value={guestPhone}
								maxlength="30"
								autocomplete="tel"
								inputmode="tel"
							/></label
						>
					</div>
					<label
						><span>Order note</span><textarea
							bind:value={orderNote}
							maxlength="500"
							placeholder="Allergies or preparation notes"></textarea></label
					>
					<label
						><span>Discount code</span><input
							bind:value={discountCode}
							maxlength="50"
							placeholder="Optional"
						/></label
					>
				</div>
				<div class="form-card">
					<h2>Payment</h2>
					<div class="choice-grid">
						{#if context.counterPaymentEnabled}<button
								class:active={payment === 'pay_at_counter'}
								onclick={() => (payment = 'pay_at_counter')}
								>Pay at counter<span>Kitchen receives it after payment</span></button
							>{/if}
						{#if context.digitalPaymentEnabled}<button
								class:active={payment === 'digital'}
								onclick={() => (payment = 'digital')}
								>Pay on phone<span>Fast confirmation</span></button
							>{/if}
					</div>
				</div>
				{#if error}<p class="inline-error" role="alert">{error}</p>{/if}
			</section>
			<aside class="summary-card">
				<span class="eyebrow">Order summary</span>
				<div><span>Subtotal</span><strong>{money(cartSubtotal)}</strong></div>
				<div><span>Tax and discounts</span><span>Calculated securely at checkout</span></div>
				<hr />
				<button disabled={busy || !cart.length} onclick={submitOrder}
					>{busy ? 'Placing order…' : `Place order · ${money(cartSubtotal)}`}</button
				>
				<p>Prices and availability are verified by the restaurant before your order is created.</p>
			</aside>
		</main>
	{:else if context && step === 'tracking' && order}
		<main class="tracking-wrap">
			<section class="order-code-card">
				<span class="eyebrow">Your order code</span>
				<h1>{order.orderCode.split('-').slice(-1)[0]}</h1>
				<p>{order.orderCode}</p>
				<div class="status-pill status-{orderStatus?.status ?? order.status}">
					{orderStatus?.customerStatus ?? 'Order created'}
				</div>
			</section>
			<section class="tracker-card">
				<h2>{orderStatus?.customerStatus ?? 'Waiting for confirmation'}</h2>
				<p>{paymentMessage}</p>
				<div class="steps">
					{#each ['paid', 'preparing', 'served', 'completed'] as statusName, index}
						{@const orderIndex = ['pending', 'paid', 'preparing', 'served', 'completed'].indexOf(
							orderStatus?.status ?? order.status
						)}
						<div class:done={orderIndex >= index + 1}>
							<span>{orderIndex >= index + 1 ? '✓' : index + 1}</span>
							<p>
								{statusName === 'paid'
									? 'Received'
									: statusName === 'served' && fulfillment !== 'table_service'
										? 'Ready'
										: statusName[0].toUpperCase() + statusName.slice(1)}
							</p>
						</div>
					{/each}
				</div>
				<div class="receipt">
					<div>
						<span>Total</span><strong>{money(orderStatus?.totalAmount ?? order.totalAmount)}</strong
						>
					</div>
					<div><span>Fulfillment</span><strong>{fulfillment.replaceAll('_', ' ')}</strong></div>
					{#if orderStatus?.sourceName}<div>
							<span>Table</span><strong>{orderStatus.sourceName}</strong>
						</div>{/if}
				</div>
				<button class="secondary" onclick={() => window.print()}>Print receipt</button>
				{#if context.channel !== 'kiosk'}<button class="text-button" onclick={resetOrder}
						>Start another order</button
					>{/if}
			</section>
		</main>
	{/if}

	{#if selected}
		<div
			class="modal-backdrop"
			role="presentation"
			onclick={(event) => event.currentTarget === event.target && (selected = null)}
		>
			<div class="product-modal" role="dialog" aria-modal="true" aria-labelledby="product-title">
				<button class="modal-close" aria-label="Close" onclick={() => (selected = null)}>×</button>
				<div class="modal-image">
					{#if selected.imageUrl}<img src={selected.imageUrl} alt="" />{:else}<span>🍽️</span>{/if}
				</div>
				<div class="modal-content">
					<span class="eyebrow">Made to order</span>
					<h2 id="product-title">{selected.name}</h2>
					<p>{selected.description || 'Prepared fresh for your order.'}</p>
					<strong class="modal-price">{money(selected.price)}</strong>
					{#if selected.availableAddons.length}<fieldset>
							<legend>Make it yours</legend>{#each selected.availableAddons as addon}<label
									class="addon"
									><input
										type="checkbox"
										checked={selectedAddonIds.includes(addon.id)}
										onchange={(event) =>
											(selectedAddonIds = event.currentTarget.checked
												? [...selectedAddonIds, addon.id]
												: selectedAddonIds.filter((id) => id !== addon.id))}
									/><span>{addon.name}</span><strong>+{money(addon.price)}</strong></label
								>{/each}
						</fieldset>{/if}
					<label
						><span>Special request</span><textarea
							bind:value={selectedNote}
							maxlength="255"
							placeholder="Optional"></textarea></label
					>
					<div class="modal-action">
						<div class="quantity">
							<button onclick={() => (selectedQuantity = Math.max(1, selectedQuantity - 1))}
								>−</button
							><span>{selectedQuantity}</span><button
								onclick={() => (selectedQuantity = Math.min(25, selectedQuantity + 1))}>+</button
							>
						</div>
						<button class="primary" onclick={addSelected}
							>Add · {money(
								(selected.price +
									selected.availableAddons
										.filter((addon) => selectedAddonIds.includes(addon.id))
										.reduce((sum, addon) => sum + addon.price, 0)) *
									selectedQuantity
							)}</button
						>
					</div>
				</div>
			</div>
		</div>
	{/if}

	{#if accountOpen}
		<div class="modal-backdrop" role="presentation">
			<div class="account-modal" role="dialog" aria-modal="true" aria-labelledby="account-title">
				<button class="modal-close" onclick={() => (accountOpen = false)}>×</button><span
					class="eyebrow">Foodstore rewards</span
				>
				<h2 id="account-title">
					{accountMode === 'login' ? 'Welcome back' : 'Create your account'}
				</h2>
				<p>Signing in is optional. Guest checkout always remains available.</p>
				{#if accountMode === 'register'}<label
						><span>Name</span><input bind:value={guestName} /></label
					><label><span>Email</span><input type="email" bind:value={email} /></label><label
						><span>Phone</span><input bind:value={guestPhone} /></label
					>{/if}
				<label><span>Username</span><input bind:value={username} autocomplete="username" /></label
				><label
					><span>Password</span><input
						type="password"
						bind:value={password}
						autocomplete={accountMode === 'login' ? 'current-password' : 'new-password'}
					/></label
				>
				<button class="primary full" disabled={busy} onclick={accountAction}
					>{busy ? 'Please wait…' : accountMode === 'login' ? 'Sign in' : 'Create account'}</button
				><button
					class="text-button"
					onclick={() => (accountMode = accountMode === 'login' ? 'register' : 'login')}
					>{accountMode === 'login'
						? 'New here? Create an account'
						: 'Already registered? Sign in'}</button
				>
			</div>
		</div>
	{/if}
</div>

<style>
	:global(body) {
		background: #f7f4ee;
		color: #17231c;
	}
	:global(button),
	:global(input),
	:global(textarea) {
		font: inherit;
	}
	.order-shell {
		min-height: 100vh;
		--green: #173f2d;
		--lime: #c7f36b;
		--cream: #f7f4ee;
		--orange: #f47b45;
	}
	.topbar {
		height: 76px;
		display: grid;
		grid-template-columns: 1fr auto 1fr;
		align-items: center;
		padding: 0 clamp(18px, 4vw, 64px);
		background: rgba(247, 244, 238, 0.94);
		border-bottom: 1px solid #dedbd2;
		position: sticky;
		top: 0;
		z-index: 30;
		backdrop-filter: blur(12px);
	}
	.brand {
		color: var(--green);
		text-decoration: none;
		display: flex;
		align-items: center;
		gap: 10px;
		font-weight: 900;
		font-size: 20px;
		letter-spacing: -0.5px;
	}
	.brand-mark {
		display: grid;
		place-items: center;
		width: 34px;
		height: 34px;
		border-radius: 11px;
		background: var(--green);
		color: var(--lime);
	}
	.location {
		text-align: center;
		display: flex;
		flex-direction: column;
		font-size: 13px;
	}
	.location span {
		color: #6c756f;
	}
	.account-button {
		justify-self: end;
		border: 1px solid #cad0c9;
		background: #fff;
		border-radius: 999px;
		padding: 10px 17px;
		font-weight: 800;
		color: var(--green);
	}
	.hero-strip {
		margin: 24px auto 0;
		width: min(1180px, calc(100% - 32px));
		min-height: 250px;
		padding: clamp(32px, 6vw, 70px);
		border-radius: 34px;
		background: linear-gradient(125deg, #173f2d, #286047);
		color: white;
		display: flex;
		justify-content: space-between;
		align-items: center;
		overflow: hidden;
		position: relative;
		box-shadow: 0 24px 70px #173f2d24;
	}
	.hero-strip:after {
		content: '';
		position: absolute;
		width: 340px;
		height: 340px;
		border: 70px solid #ffffff0e;
		border-radius: 50%;
		right: -100px;
		top: -150px;
	}
	.eyebrow {
		font-size: 12px;
		text-transform: uppercase;
		letter-spacing: 1.8px;
		font-weight: 900;
		color: #668171;
	}
	.hero-strip .eyebrow {
		color: var(--lime);
	}
	h1 {
		font-size: clamp(36px, 6vw, 70px);
		line-height: 0.98;
		letter-spacing: -3px;
		margin: 12px 0 18px;
		max-width: 700px;
	}
	.hero-strip p {
		color: #d8e5dd;
		max-width: 520px;
		font-size: 17px;
	}
	.hero-orb {
		width: 150px;
		height: 150px;
		border-radius: 50%;
		background: var(--lime);
		display: grid;
		place-items: center;
		font-size: 70px;
		transform: rotate(8deg);
		box-shadow: 0 18px 60px #0d261c80;
		z-index: 1;
	}
	.menu-wrap {
		width: min(1180px, calc(100% - 32px));
		margin: 44px auto 120px;
	}
	.menu-tools {
		display: flex;
		gap: 20px;
		justify-content: space-between;
		align-items: center;
		margin-bottom: 28px;
	}
	.categories {
		display: flex;
		gap: 8px;
		overflow: auto;
		padding: 4px;
	}
	.categories button,
	.choice-grid button {
		border: 1px solid #d9d8cf;
		background: #fff;
		border-radius: 999px;
		padding: 11px 18px;
		white-space: nowrap;
		font-weight: 800;
		color: #526057;
	}
	.categories button.active,
	.choice-grid button.active {
		background: var(--green);
		color: #fff;
		border-color: var(--green);
	}
	.search {
		display: flex;
		align-items: center;
		gap: 8px;
		background: #fff;
		border: 1px solid #d9d8cf;
		border-radius: 999px;
		padding: 0 16px;
		min-width: 240px;
	}
	.search input {
		border: 0;
		outline: 0;
		background: transparent;
		padding: 12px 0;
		width: 100%;
	}
	.product-grid {
		display: grid;
		grid-template-columns: repeat(3, 1fr);
		gap: 18px;
	}
	.product-card {
		text-align: left;
		border: 1px solid #e0ded6;
		background: #fff;
		border-radius: 24px;
		padding: 0;
		overflow: hidden;
		position: relative;
		box-shadow: 0 10px 30px #25382d0a;
		transition:
			0.2s transform,
			0.2s box-shadow;
	}
	.product-card:hover {
		transform: translateY(-4px);
		box-shadow: 0 18px 45px #25382d18;
	}
	.product-image {
		height: 190px;
		background: linear-gradient(135deg, #e7eee8, #f2e7d8);
		display: grid;
		place-items: center;
		font-size: 60px;
	}
	.product-image img,
	.modal-image img {
		width: 100%;
		height: 100%;
		object-fit: cover;
	}
	.product-copy {
		padding: 20px;
	}
	.product-category {
		font-size: 11px;
		text-transform: uppercase;
		letter-spacing: 1.3px;
		color: #7b867f;
		font-weight: 800;
	}
	.product-copy h2 {
		font-size: 20px;
		margin: 7px 0;
	}
	.product-copy p {
		color: #6c756f;
		font-size: 14px;
		line-height: 1.5;
		height: 42px;
		overflow: hidden;
	}
	.product-copy strong {
		display: block;
		margin-top: 13px;
		color: var(--green);
		font-size: 18px;
	}
	.add-dot {
		position: absolute;
		right: 18px;
		bottom: 18px;
		width: 38px;
		height: 38px;
		border-radius: 50%;
		display: grid;
		place-items: center;
		background: var(--lime);
		font-weight: 900;
		font-size: 23px;
	}
	.cart-bar {
		position: fixed;
		z-index: 25;
		bottom: 18px;
		left: 50%;
		transform: translateX(-50%);
		width: min(650px, calc(100% - 28px));
		border: 0;
		border-radius: 18px;
		background: var(--green);
		color: white;
		padding: 17px 22px;
		display: flex;
		justify-content: space-between;
		box-shadow: 0 18px 50px #17231c55;
	}
	.cart-bar span {
		color: #c7d6cc;
	}
	.checkout-layout {
		width: min(1120px, calc(100% - 32px));
		margin: 45px auto 100px;
		display: grid;
		grid-template-columns: minmax(0, 1fr) 360px;
		gap: 30px;
	}
	.checkout-main > h1 {
		font-size: 48px;
	}
	.back,
	.text-button {
		border: 0;
		background: transparent;
		color: var(--green);
		font-weight: 800;
		padding: 8px 0;
	}
	.cart-list,
	.form-card,
	.summary-card,
	.tracker-card,
	.order-code-card {
		background: #fff;
		border: 1px solid #e0ded6;
		border-radius: 24px;
	}
	.cart-item {
		display: flex;
		justify-content: space-between;
		align-items: center;
		padding: 22px;
		border-bottom: 1px solid #eeeae2;
	}
	.cart-item:last-child {
		border: 0;
	}
	.cart-item h2 {
		margin: 0 0 6px;
		font-size: 18px;
	}
	.cart-item p {
		margin: 3px 0;
		color: #747d77;
		font-size: 13px;
	}
	.quantity {
		display: flex;
		align-items: center;
		gap: 14px;
	}
	.quantity button {
		border: 1px solid #d8dbd6;
		background: #fff;
		width: 38px;
		height: 38px;
		border-radius: 50%;
		font-size: 20px;
	}
	.form-card {
		margin-top: 20px;
		padding: 24px;
	}
	.form-card h2 {
		margin: 0 0 18px;
	}
	.choice-grid {
		display: grid;
		grid-template-columns: repeat(2, 1fr);
		gap: 10px;
	}
	.choice-grid button {
		border-radius: 14px;
		white-space: normal;
		display: flex;
		flex-direction: column;
		gap: 5px;
	}
	.choice-grid button span {
		font-size: 11px;
		font-weight: 500;
		opacity: 0.75;
	}
	.field-grid {
		display: grid;
		grid-template-columns: 1fr 1fr;
		gap: 12px;
		margin-top: 18px;
	}
	label {
		display: flex;
		flex-direction: column;
		gap: 7px;
		margin-top: 14px;
		font-weight: 750;
		font-size: 13px;
	}
	input,
	textarea {
		border: 1px solid #cfd4cf;
		border-radius: 12px;
		padding: 12px;
		background: #fff;
		outline: none;
	}
	input:focus,
	textarea:focus {
		border-color: var(--green);
		box-shadow: 0 0 0 3px #173f2d15;
	}
	textarea {
		resize: vertical;
		min-height: 82px;
	}
	.summary-card {
		padding: 26px;
		position: sticky;
		top: 100px;
		height: max-content;
	}
	.summary-card > div,
	.receipt > div {
		display: flex;
		justify-content: space-between;
		gap: 20px;
		margin: 20px 0;
	}
	.summary-card hr {
		border: 0;
		border-top: 1px solid #e3e0d9;
	}
	.summary-card button,
	.primary {
		width: 100%;
		border: 0;
		border-radius: 14px;
		background: var(--green);
		color: white;
		padding: 15px;
		font-weight: 900;
	}
	.summary-card p {
		font-size: 12px;
		color: #7a827d;
		line-height: 1.5;
	}
	.inline-error {
		background: #fff0ea;
		color: #a43d19;
		padding: 12px 15px;
		border-radius: 12px;
	}
	.tracking-wrap {
		width: min(960px, calc(100% - 32px));
		margin: 55px auto;
		display: grid;
		grid-template-columns: 340px 1fr;
		gap: 24px;
	}
	.order-code-card {
		background: var(--green);
		color: white;
		padding: 34px;
		text-align: center;
	}
	.order-code-card .eyebrow {
		color: var(--lime);
	}
	.order-code-card h1 {
		font-size: 90px;
		margin: 35px 0 0;
	}
	.order-code-card > p {
		color: #a9bbaf;
	}
	.status-pill {
		margin-top: 35px;
		background: #ffffff18;
		border-radius: 999px;
		padding: 12px;
		font-weight: 850;
	}
	.tracker-card {
		padding: 34px;
	}
	.tracker-card h2 {
		font-size: 30px;
		margin: 0 0 9px;
	}
	.tracker-card > p {
		color: #68736c;
		line-height: 1.6;
	}
	.steps {
		display: grid;
		grid-template-columns: repeat(4, 1fr);
		gap: 8px;
		margin: 38px 0;
	}
	.steps > div {
		text-align: center;
		color: #9da39f;
		position: relative;
	}
	.steps > div:before {
		content: '';
		position: absolute;
		top: 18px;
		left: -50%;
		width: 100%;
		height: 2px;
		background: #dde0dc;
	}
	.steps > div:first-child:before {
		display: none;
	}
	.steps span {
		position: relative;
		z-index: 1;
		margin: auto;
		width: 38px;
		height: 38px;
		border-radius: 50%;
		background: #e8e9e6;
		display: grid;
		place-items: center;
		font-weight: 900;
	}
	.steps .done {
		color: var(--green);
	}
	.steps .done span {
		background: var(--lime);
	}
	.steps .done:before {
		background: var(--lime);
	}
	.steps p {
		font-size: 12px;
		font-weight: 800;
	}
	.receipt {
		background: #f7f5f0;
		border-radius: 15px;
		padding: 4px 18px;
		text-transform: capitalize;
	}
	.secondary {
		width: 100%;
		margin-top: 18px;
		border: 1px solid #cfd4cf;
		background: white;
		border-radius: 13px;
		padding: 13px;
		font-weight: 800;
	}
	.tracker-card > .text-button {
		width: 100%;
		margin-top: 8px;
	}
	.modal-backdrop {
		position: fixed;
		inset: 0;
		background: #0e1c15aa;
		z-index: 50;
		display: grid;
		place-items: center;
		padding: 18px;
		backdrop-filter: blur(5px);
	}
	.product-modal {
		width: min(820px, 100%);
		max-height: 92vh;
		overflow: auto;
		background: #fff;
		border-radius: 28px;
		display: grid;
		grid-template-columns: 42% 1fr;
		position: relative;
	}
	.modal-close {
		position: absolute;
		right: 16px;
		top: 16px;
		width: 38px;
		height: 38px;
		border: 0;
		border-radius: 50%;
		background: #fff;
		box-shadow: 0 4px 20px #0002;
		font-size: 24px;
		z-index: 2;
	}
	.modal-image {
		min-height: 500px;
		background: #eef0ea;
		display: grid;
		place-items: center;
		font-size: 70px;
	}
	.modal-content {
		padding: 38px;
	}
	.modal-content h2,
	.account-modal h2 {
		font-size: 34px;
		letter-spacing: -1px;
		margin: 8px 0;
	}
	.modal-content > p,
	.account-modal > p {
		color: #737d76;
		line-height: 1.5;
	}
	.modal-price {
		font-size: 20px;
		color: var(--green);
	}
	fieldset {
		border: 0;
		padding: 0;
		margin: 25px 0;
	}
	legend {
		font-weight: 900;
		margin-bottom: 8px;
	}
	.addon {
		flex-direction: row;
		align-items: center;
		border-bottom: 1px solid #eee;
		padding: 10px 0;
		margin: 0;
	}
	.addon input {
		width: 18px;
		height: 18px;
	}
	.addon strong {
		margin-left: auto;
	}
	.modal-action {
		display: grid;
		grid-template-columns: auto 1fr;
		gap: 16px;
		align-items: center;
		margin-top: 20px;
	}
	.modal-action .primary {
		width: auto;
	}
	.account-modal {
		width: min(440px, 100%);
		background: #fff;
		border-radius: 25px;
		padding: 34px;
		position: relative;
	}
	.full {
		margin-top: 20px;
	}
	.state-panel {
		min-height: calc(100vh - 76px);
		display: grid;
		place-content: center;
		text-align: center;
		padding: 30px;
	}
	.state-panel h1 {
		font-size: 36px;
		letter-spacing: -1px;
	}
	.spinner {
		width: 45px;
		height: 45px;
		border: 4px solid #dce3dd;
		border-top-color: var(--green);
		border-radius: 50%;
		animation: spin 1s linear infinite;
		margin: auto;
	}
	.error-state > span {
		margin: auto;
		width: 55px;
		height: 55px;
		border-radius: 50%;
		display: grid;
		place-items: center;
		background: #f7d2c2;
		color: #8a3114;
		font-size: 30px;
		font-weight: 900;
	}
	@keyframes spin {
		to {
			transform: rotate(360deg);
		}
	}
	@media (max-width: 850px) {
		.product-grid {
			grid-template-columns: repeat(2, 1fr);
		}
		.checkout-layout,
		.tracking-wrap {
			grid-template-columns: 1fr;
		}
		.summary-card {
			position: static;
			order: -1;
		}
		.hero-orb {
			display: none;
		}
		.topbar {
			grid-template-columns: 1fr auto;
		}
		.location {
			display: none;
		}
		.product-modal {
			grid-template-columns: 1fr;
		}
		.modal-image {
			min-height: 210px;
			height: 210px;
		}
		.steps {
			gap: 2px;
		}
	}
	@media (max-width: 560px) {
		.topbar {
			height: 66px;
			padding: 0 15px;
		}
		.account-button {
			padding: 8px 12px;
		}
		.hero-strip {
			min-height: 220px;
			padding: 30px 24px;
			border-radius: 25px;
		}
		.hero-strip h1 {
			font-size: 42px;
			letter-spacing: -2px;
		}
		.menu-tools {
			align-items: stretch;
			flex-direction: column;
		}
		.search {
			min-width: 0;
		}
		.product-grid {
			grid-template-columns: 1fr;
		}
		.product-card {
			display: grid;
			grid-template-columns: 125px 1fr;
		}
		.product-image {
			height: 100%;
			min-height: 165px;
		}
		.product-copy p {
			height: auto;
		}
		.checkout-main > h1 {
			font-size: 38px;
		}
		.field-grid,
		.choice-grid {
			grid-template-columns: 1fr;
		}
		.tracking-wrap {
			margin-top: 22px;
		}
		.order-code-card h1 {
			font-size: 72px;
		}
		.tracker-card,
		.order-code-card {
			padding: 25px;
		}
		.steps p {
			font-size: 10px;
		}
		.product-modal {
			max-height: 96vh;
		}
		.modal-content {
			padding: 25px;
		}
		.modal-action {
			grid-template-columns: 1fr;
		}
		.modal-action .quantity {
			justify-content: center;
		}
		.modal-action .primary {
			width: 100%;
		}
	}
	@media (prefers-reduced-motion: reduce) {
		* {
			scroll-behavior: auto !important;
			animation-duration: 0.01ms !important;
			transition-duration: 0.01ms !important;
		}
	}
	@media print {
		.topbar,
		.secondary,
		.text-button {
			display: none;
		}
		.order-shell {
			background: white;
		}
		.tracking-wrap {
			display: block;
		}
		.order-code-card,
		.tracker-card {
			margin-bottom: 20px;
			break-inside: avoid;
		}
	}
</style>
