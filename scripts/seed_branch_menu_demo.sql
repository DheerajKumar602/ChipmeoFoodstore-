-- Foodstore demo catalogue seed for PostgreSQL.
-- Run after EF Core migrations. This replaces catalogue data only for the
-- Demo Bistro organization; it never deletes another tenant's data or orders.
-- Dependency order: organization -> branches -> categories -> menu items -> combos.

BEGIN;

DO $$
DECLARE
    v_organization_id uuid;
    v_cbd_branch_id uuid;
    v_west_branch_id uuid;
    v_demo_branch_ids uuid[];
BEGIN
    INSERT INTO organizations (id, name, slug, legal_name, currency_code, time_zone, is_active, created_at, updated_at)
    VALUES (gen_random_uuid(), 'Demo Bistro', 'demo-bistro', 'Demo Bistro Ltd', 'KES', 'Africa/Nairobi', true, now(), now())
    ON CONFLICT (slug) DO UPDATE
        SET name = EXCLUDED.name, legal_name = EXCLUDED.legal_name, is_active = true, updated_at = now()
    RETURNING id INTO v_organization_id;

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

    v_demo_branch_ids := ARRAY[v_cbd_branch_id, v_west_branch_id];

    -- Do not remove a catalogue item that has already been used in an order.
    -- This keeps order history intact and rolls back the entire replacement safely.
    IF EXISTS (
        SELECT 1
        FROM order_items oi
        JOIN menu_items mi ON mi.id = oi.menu_item_id
        WHERE mi.branch_id = ANY(v_demo_branch_ids)
    ) THEN
        RAISE EXCEPTION 'Cannot replace Demo Bistro catalogue because one or more menu items are already used in orders.';
    END IF;

    IF EXISTS (
        SELECT 1
        FROM order_item_addons oia
        JOIN addons a ON a.id = oia.addon_id
        WHERE a.branch_id = ANY(v_demo_branch_ids)
    ) THEN
        RAISE EXCEPTION 'Cannot replace Demo Bistro catalogue because one or more add-ons are already used in orders.';
    END IF;

    -- Delete the old demo catalogue from lower level to upper level.
    DELETE FROM combos WHERE branch_id = ANY(v_demo_branch_ids);
    DELETE FROM menu_items WHERE branch_id = ANY(v_demo_branch_ids);
    DELETE FROM addons WHERE branch_id = ANY(v_demo_branch_ids);
    DELETE FROM categories WHERE branch_id = ANY(v_demo_branch_ids);

    INSERT INTO categories (id, branch_id, name, description, is_active, created_at, updated_at)
    SELECT gen_random_uuid(), v_cbd_branch_id, seed.name, seed.description, true, now(), now()
    FROM (VALUES
        ('Burgers', 'Burgers and burger meals'),
        ('Pizzas', 'Fresh oven-baked pizzas'),
        ('Indian Meals', 'Comfort Indian meals'),
        ('Coffee', 'Hot and cold coffee'),
        ('Desserts', 'Ice creams and desserts'),
        ('Sides', 'Fries and garlic bread'),
        ('Chicken', 'Chicken meals and buckets'),
        ('Breakfast', 'Breakfast plates'),
        ('Drinks', 'Cold drinks and soft drinks')
    ) AS seed(name, description);

    INSERT INTO menu_items (id, branch_id, category_id, name, description, price, is_active, created_at, updated_at)
    SELECT gen_random_uuid(), v_cbd_branch_id, c.id, seed.name, seed.description, seed.price, true, now(), now()
    FROM (VALUES
        ('Burgers', 'Burger', 'Classic grilled burger with house sauce', 550::numeric),
        ('Pizzas', 'Pizza', 'Cheese and vegetable pizza', 900::numeric),
        ('Indian Meals', 'Rajma Chawal', 'Rajma curry served with steamed rice', 450::numeric),
        ('Coffee', 'Coffee', 'Freshly brewed coffee', 220::numeric),
        ('Desserts', 'Ice Cream', 'Vanilla ice cream scoop', 180::numeric),
        ('Sides', 'Fries', 'Crispy salted fries', 180::numeric),
        ('Sides', 'Garlic Bread', 'Toasted garlic bread', 220::numeric),
        ('Chicken', 'Chicken Bucket', 'Sharing bucket of crispy chicken', 1200::numeric),
        ('Breakfast', 'Pancakes', 'Pancakes with syrup', 350::numeric),
        ('Drinks', 'Coke', 'Chilled Coca-Cola', 120::numeric),
        ('Drinks', 'Soft Drink', 'Choice of chilled soft drink', 120::numeric)
    ) AS seed(category_name, name, description, price)
    JOIN categories c ON c.branch_id = v_cbd_branch_id AND c.name = seed.category_name;

    -- Sources are retained across replacements because they are operational settings, not catalogue data.
    INSERT INTO sources (id, branch_id, name, is_active, created_at, updated_at)
    SELECT gen_random_uuid(), v_cbd_branch_id, seed.name, true, now(), now()
    FROM (VALUES ('Counter'), ('Takeaway'), ('Delivery'), ('Online')) AS seed(name)
    WHERE NOT EXISTS (
        SELECT 1 FROM sources s WHERE s.branch_id = v_cbd_branch_id AND s.name = seed.name
    );

    INSERT INTO combos (id, branch_id, name, combo_price, description, is_active, created_at, updated_at)
    SELECT gen_random_uuid(), v_cbd_branch_id, seed.name, seed.combo_price, seed.description, true, now(), now()
    FROM (VALUES
        ('Burger + Fries + Coke', 780::numeric, 'Burger, fries and Coke'),
        ('Pizza + Garlic Bread + Drink', 1100::numeric, 'Pizza, garlic bread and a soft drink'),
        ('Family Meal', 2200::numeric, 'Two burgers, pizza, garlic bread and drinks'),
        ('Chicken Bucket Combo', 1450::numeric, 'Chicken bucket, fries and a soft drink'),
        ('Breakfast Combo', 520::numeric, 'Pancakes and coffee')
    ) AS seed(name, combo_price, description);

    INSERT INTO combo_items (id, combo_id, menu_item_id, quantity, created_at, updated_at)
    SELECT gen_random_uuid(), combo.id, menu_item.id, items.quantity, now(), now()
    FROM (VALUES
        ('Burger + Fries + Coke', 'Burger', 1),
        ('Burger + Fries + Coke', 'Fries', 1),
        ('Burger + Fries + Coke', 'Coke', 1),
        ('Pizza + Garlic Bread + Drink', 'Pizza', 1),
        ('Pizza + Garlic Bread + Drink', 'Garlic Bread', 1),
        ('Pizza + Garlic Bread + Drink', 'Soft Drink', 1),
        ('Family Meal', 'Burger', 2),
        ('Family Meal', 'Pizza', 1),
        ('Family Meal', 'Garlic Bread', 1),
        ('Family Meal', 'Soft Drink', 2),
        ('Chicken Bucket Combo', 'Chicken Bucket', 1),
        ('Chicken Bucket Combo', 'Fries', 1),
        ('Chicken Bucket Combo', 'Soft Drink', 1),
        ('Breakfast Combo', 'Pancakes', 1),
        ('Breakfast Combo', 'Coffee', 1)
    ) AS items(combo_name, menu_item_name, quantity)
    JOIN combos combo ON combo.branch_id = v_cbd_branch_id AND combo.name = items.combo_name
    JOIN menu_items menu_item ON menu_item.branch_id = v_cbd_branch_id AND menu_item.name = items.menu_item_name;

    IF (SELECT count(*) FROM categories WHERE branch_id = v_cbd_branch_id) <> 9 THEN
        RAISE EXCEPTION 'Seed validation failed: the CBD branch must have exactly nine catalogue categories.';
    END IF;

    IF (SELECT count(*) FROM menu_items WHERE branch_id = v_cbd_branch_id) <> 11 THEN
        RAISE EXCEPTION 'Seed validation failed: the CBD branch must have exactly eleven menu items.';
    END IF;

    IF (SELECT count(*) FROM combos WHERE branch_id = v_cbd_branch_id) <> 5 THEN
        RAISE EXCEPTION 'Seed validation failed: the CBD branch must have exactly five combos.';
    END IF;

    -- Branch-bound lower-level dependencies must stay inside the CBD branch.
    IF EXISTS (
        SELECT 1 FROM menu_items m JOIN categories c ON c.id = m.category_id
        WHERE m.branch_id = v_cbd_branch_id AND c.branch_id IS DISTINCT FROM m.branch_id
    ) OR EXISTS (
        SELECT 1 FROM combo_items ci
        JOIN combos c ON c.id = ci.combo_id
        JOIN menu_items m ON m.id = ci.menu_item_id
        WHERE c.branch_id = v_cbd_branch_id AND m.branch_id IS DISTINCT FROM c.branch_id
    ) THEN
        RAISE EXCEPTION 'Seed validation failed: a lower-level catalogue record belongs to another branch.';
    END IF;
END $$;

COMMIT;
