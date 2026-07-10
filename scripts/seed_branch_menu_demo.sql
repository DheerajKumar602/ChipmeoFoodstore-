-- Foodstore demo seed for PostgreSQL.
-- Run after EF Core migrations. The script is repeatable and never deletes data.
-- It seeds in dependency order: organization -> branches -> categories/add-ons/sources
-- -> menu items -> combos.

BEGIN;

DO $$
DECLARE
    v_organization_id uuid;
    v_cbd_branch_id uuid;
    v_west_branch_id uuid;
    v_coffee_category_id uuid;
    v_breakfast_category_id uuid;
    v_main_category_id uuid;
    v_dessert_category_id uuid;
    v_west_coffee_category_id uuid;
    v_extra_shot_id uuid;
    v_oat_milk_id uuid;
    v_avocado_id uuid;
    v_latte_id uuid;
    v_burger_id uuid;
BEGIN
    INSERT INTO organizations (id, name, slug, legal_name, currency_code, time_zone, is_active, created_at, updated_at)
    VALUES (gen_random_uuid(), 'Demo Bistro', 'demo-bistro', 'Demo Bistro Ltd', 'KES', 'Africa/Nairobi', true, now(), now())
    ON CONFLICT (slug) DO UPDATE
        SET name = EXCLUDED.name, legal_name = EXCLUDED.legal_name, updated_at = now()
    RETURNING id INTO v_organization_id;

    -- INSERT .. ON CONFLICT returns the existing row too, so the organization is stable across reruns.
    INSERT INTO branches (id, organization_id, name, code, address, city, phone, opening_hours, kitchen_routing, is_active, created_at, updated_at)
    VALUES (gen_random_uuid(), v_organization_id, 'CBD Branch', 'CBD', '1 Market Street', 'Nairobi', '+254700000001',
            '{"mon-sun":"07:00-22:00"}'::jsonb, 'main-kitchen', true, now(), now())
    ON CONFLICT (organization_id, code) DO UPDATE
        SET name = EXCLUDED.name, address = EXCLUDED.address, city = EXCLUDED.city, phone = EXCLUDED.phone,
            opening_hours = EXCLUDED.opening_hours, kitchen_routing = EXCLUDED.kitchen_routing, is_active = true, updated_at = now()
    RETURNING id INTO v_cbd_branch_id;

    INSERT INTO branches (id, organization_id, name, code, address, city, phone, opening_hours, kitchen_routing, is_active, created_at, updated_at)
    VALUES (gen_random_uuid(), v_organization_id, 'Westlands Branch', 'WEST', '20 Parklands Road', 'Nairobi', '+254700000002',
            '{"mon-sun":"08:00-21:00"}'::jsonb, 'west-kitchen', true, now(), now())
    ON CONFLICT (organization_id, code) DO UPDATE
        SET name = EXCLUDED.name, address = EXCLUDED.address, city = EXCLUDED.city, phone = EXCLUDED.phone,
            opening_hours = EXCLUDED.opening_hours, kitchen_routing = EXCLUDED.kitchen_routing, is_active = true, updated_at = now()
    RETURNING id INTO v_west_branch_id;

    -- Lower-level records are branch-scoped. A category is always created only after its branch exists.
    INSERT INTO categories (id, branch_id, name, description, is_active, created_at, updated_at)
    SELECT gen_random_uuid(), v_cbd_branch_id, seed.name, seed.description, true, now(), now()
    FROM (VALUES
        ('Coffee', 'Espresso and milk-based coffee'),
        ('Breakfast', 'Breakfast plates and bakery'),
        ('Main Course', 'Freshly prepared meals'),
        ('Desserts', 'Sweet treats')
    ) AS seed(name, description)
    WHERE NOT EXISTS (
        SELECT 1 FROM categories c WHERE c.branch_id = v_cbd_branch_id AND c.name = seed.name
    );

    SELECT id INTO v_coffee_category_id FROM categories WHERE branch_id = v_cbd_branch_id AND name = 'Coffee' ORDER BY id LIMIT 1;
    SELECT id INTO v_breakfast_category_id FROM categories WHERE branch_id = v_cbd_branch_id AND name = 'Breakfast' ORDER BY id LIMIT 1;
    SELECT id INTO v_main_category_id FROM categories WHERE branch_id = v_cbd_branch_id AND name = 'Main Course' ORDER BY id LIMIT 1;
    SELECT id INTO v_dessert_category_id FROM categories WHERE branch_id = v_cbd_branch_id AND name = 'Desserts' ORDER BY id LIMIT 1;

    IF v_coffee_category_id IS NULL OR v_breakfast_category_id IS NULL OR v_main_category_id IS NULL OR v_dessert_category_id IS NULL THEN
        RAISE EXCEPTION 'Category seed failed: the CBD branch must own all four demo categories.';
    END IF;

    -- A second branch gets its own category and menu item to exercise tenant isolation.
    INSERT INTO categories (id, branch_id, name, description, is_active, created_at, updated_at)
    SELECT gen_random_uuid(), v_west_branch_id, 'Coffee', 'Westlands coffee menu', true, now(), now()
    WHERE NOT EXISTS (SELECT 1 FROM categories c WHERE c.branch_id = v_west_branch_id AND c.name = 'Coffee');
    SELECT id INTO v_west_coffee_category_id FROM categories WHERE branch_id = v_west_branch_id AND name = 'Coffee' ORDER BY id LIMIT 1;
    IF v_west_coffee_category_id IS NULL THEN
        RAISE EXCEPTION 'Category seed failed: the Westlands branch must own its Coffee category.';
    END IF;

    INSERT INTO menu_items (id, branch_id, category_id, name, description, price, is_active, created_at, updated_at)
    SELECT gen_random_uuid(), v_west_branch_id, v_west_coffee_category_id, 'Westlands Americano', 'Branch-specific coffee item', 250, true, now(), now()
    WHERE NOT EXISTS (SELECT 1 FROM menu_items m WHERE m.branch_id = v_west_branch_id AND m.name = 'Westlands Americano');

    INSERT INTO addons (id, branch_id, name, price, is_active, created_at, updated_at)
    SELECT gen_random_uuid(), v_cbd_branch_id, seed.name, seed.price, true, now(), now()
    FROM (VALUES ('Extra espresso shot', 80::numeric), ('Oat milk', 100::numeric), ('Avocado', 120::numeric)) AS seed(name, price)
    WHERE NOT EXISTS (
        SELECT 1 FROM addons a WHERE a.branch_id = v_cbd_branch_id AND a.name = seed.name
    );

    SELECT id INTO v_extra_shot_id FROM addons WHERE branch_id = v_cbd_branch_id AND name = 'Extra espresso shot' ORDER BY id LIMIT 1;
    SELECT id INTO v_oat_milk_id FROM addons WHERE branch_id = v_cbd_branch_id AND name = 'Oat milk' ORDER BY id LIMIT 1;
    SELECT id INTO v_avocado_id FROM addons WHERE branch_id = v_cbd_branch_id AND name = 'Avocado' ORDER BY id LIMIT 1;

    INSERT INTO sources (id, branch_id, name, is_active, created_at, updated_at)
    SELECT gen_random_uuid(), v_cbd_branch_id, seed.name, true, now(), now()
    FROM (VALUES ('Counter'), ('Takeaway'), ('Delivery'), ('Online')) AS seed(name)
    WHERE NOT EXISTS (
        SELECT 1 FROM sources s WHERE s.branch_id = v_cbd_branch_id AND s.name = seed.name
    );

    INSERT INTO menu_items (id, branch_id, category_id, name, description, price, is_active, created_at, updated_at)
    SELECT gen_random_uuid(), v_cbd_branch_id, seed.category_id, seed.name, seed.description, seed.price, true, now(), now()
    FROM (VALUES
        (v_coffee_category_id, 'Cappuccino', 'Double espresso with steamed milk foam', 300::numeric),
        (v_coffee_category_id, 'Iced Latte', 'Cold espresso, milk and ice', 320::numeric),
        (v_breakfast_category_id, 'Avocado Toast', 'Sourdough, avocado and poached egg', 520::numeric),
        (v_main_category_id, 'Bistro Burger', 'Beef burger, fries and house sauce', 850::numeric),
        (v_dessert_category_id, 'Chocolate Brownie', 'Warm brownie with vanilla cream', 280::numeric)
    ) AS seed(category_id, name, description, price)
    WHERE NOT EXISTS (
        SELECT 1 FROM menu_items m WHERE m.branch_id = v_cbd_branch_id AND m.name = seed.name
    );

    SELECT id INTO v_latte_id FROM menu_items WHERE branch_id = v_cbd_branch_id AND name = 'Iced Latte' ORDER BY id LIMIT 1;
    SELECT id INTO v_burger_id FROM menu_items WHERE branch_id = v_cbd_branch_id AND name = 'Bistro Burger' ORDER BY id LIMIT 1;

    IF v_latte_id IS NULL OR v_burger_id IS NULL OR v_extra_shot_id IS NULL OR v_oat_milk_id IS NULL OR v_avocado_id IS NULL THEN
        RAISE EXCEPTION 'Menu dependency seed failed: required menu items or add-ons are missing.';
    END IF;

    INSERT INTO menu_item_addons (id, menu_item_id, addon_id, is_active, created_at, updated_at)
    SELECT gen_random_uuid(), v_latte_id, addon_id, true, now(), now()
    FROM unnest(ARRAY[v_extra_shot_id, v_oat_milk_id]) AS addon_id
    ON CONFLICT (menu_item_id, addon_id) DO UPDATE SET is_active = true, updated_at = now();

    INSERT INTO menu_item_addons (id, menu_item_id, addon_id, is_active, created_at, updated_at)
    VALUES (gen_random_uuid(), v_burger_id, v_avocado_id, true, now(), now())
    ON CONFLICT (menu_item_id, addon_id) DO UPDATE SET is_active = true, updated_at = now();

    -- A combo is only created after every referenced menu item exists in the same branch.
    INSERT INTO combos (id, branch_id, name, combo_price, description, is_active, created_at, updated_at)
    SELECT gen_random_uuid(), v_cbd_branch_id, 'Bistro Lunch Combo', 1050, 'Bistro Burger with Iced Latte', true, now(), now()
    WHERE NOT EXISTS (SELECT 1 FROM combos c WHERE c.branch_id = v_cbd_branch_id AND c.name = 'Bistro Lunch Combo');

    INSERT INTO combo_items (id, combo_id, menu_item_id, quantity, created_at, updated_at)
    SELECT gen_random_uuid(), c.id, item.menu_item_id, item.quantity, now(), now()
    FROM combos c
    CROSS JOIN (VALUES (v_burger_id, 1), (v_latte_id, 1)) AS item(menu_item_id, quantity)
    WHERE c.id = (SELECT id FROM combos WHERE branch_id = v_cbd_branch_id AND name = 'Bistro Lunch Combo' ORDER BY id LIMIT 1)
    ON CONFLICT (combo_id, menu_item_id) DO UPDATE SET quantity = EXCLUDED.quantity, updated_at = now();

    -- Final guard: no seeded lower-level record may point at another branch.
    IF EXISTS (
        SELECT 1
        FROM menu_items m
        JOIN categories c ON c.id = m.category_id
        WHERE m.branch_id = v_cbd_branch_id AND c.branch_id IS DISTINCT FROM m.branch_id
    ) THEN
        RAISE EXCEPTION 'Seed validation failed: a menu item references a category from another branch.';
    END IF;

    IF EXISTS (
        SELECT 1
        FROM menu_item_addons mia
        JOIN menu_items m ON m.id = mia.menu_item_id
        JOIN addons a ON a.id = mia.addon_id
        WHERE m.branch_id = v_cbd_branch_id AND a.branch_id IS DISTINCT FROM m.branch_id
    ) THEN
        RAISE EXCEPTION 'Seed validation failed: a menu item references an add-on from another branch.';
    END IF;

    IF EXISTS (
        SELECT 1
        FROM combo_items ci
        JOIN combos c ON c.id = ci.combo_id
        JOIN menu_items m ON m.id = ci.menu_item_id
        WHERE c.branch_id = v_cbd_branch_id AND m.branch_id IS DISTINCT FROM c.branch_id
    ) THEN
        RAISE EXCEPTION 'Seed validation failed: a combo references a menu item from another branch.';
    END IF;
END $$;

COMMIT;
