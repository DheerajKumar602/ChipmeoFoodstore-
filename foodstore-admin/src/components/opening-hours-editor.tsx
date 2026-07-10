"use client";

import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";

export const openingHoursDays = [
  "monday",
  "tuesday",
  "wednesday",
  "thursday",
  "friday",
  "saturday",
  "sunday",
] as const;

export type OpeningHoursDay = {
  isOpen: boolean;
  openTime?: string;
  closeTime?: string;
};

export type WeeklyOpeningHours = Record<(typeof openingHoursDays)[number], OpeningHoursDay>;

const timePattern = /^([01]\d|2[0-3]):[0-5]\d$/;
const dayLabel = (day: string) => `${day.slice(0, 1).toUpperCase()}${day.slice(1)}`;

export function defaultWeeklyOpeningHours(): WeeklyOpeningHours {
  return Object.fromEntries(
    openingHoursDays.map((day) => [day, { isOpen: true, openTime: "09:00", closeTime: "22:00" }]),
  ) as WeeklyOpeningHours;
}

// A closing time at or before the opening time means the branch closes after
// midnight (overnight hours); only identical times are invalid.
export function isValidOpeningHoursDay(day: OpeningHoursDay): boolean {
  if (!day.isOpen) return !day.openTime && !day.closeTime;
  return (
    !!day.openTime &&
    !!day.closeTime &&
    timePattern.test(day.openTime) &&
    timePattern.test(day.closeTime) &&
    day.openTime !== day.closeTime
  );
}

export function isValidWeeklyOpeningHours(hours: WeeklyOpeningHours): boolean {
  return openingHoursDays.every((day) => isValidOpeningHoursDay(hours[day]));
}

export function serializeOpeningHours(hours: WeeklyOpeningHours): string {
  return JSON.stringify(hours);
}

// Parses without repairing: invalid times are preserved so validation and the
// editor can surface them instead of silently replacing user data. Returns
// null when nothing usable is stored (empty, unparseable, or not an object).
export function parseOpeningHours(value?: string): WeeklyOpeningHours | null {
  if (!value || !value.trim()) return null;
  let parsed: unknown;
  try {
    parsed = JSON.parse(value);
  } catch {
    return null;
  }
  if (!parsed || typeof parsed !== "object" || Array.isArray(parsed)) return null;
  const record = parsed as Record<string, unknown>;
  return Object.fromEntries(
    openingHoursDays.map((day) => {
      const entry = record[day];
      if (typeof entry === "string") {
        // Legacy "HH:mm-HH:mm" format
        const [openTime, closeTime] = entry.split("-").map((part) => part.trim());
        return [day, { isOpen: true, openTime, closeTime }];
      }
      if (!entry || typeof entry !== "object" || Array.isArray(entry)) {
        return [day, { isOpen: false }];
      }
      const item = entry as Record<string, unknown>;
      if (item.isOpen !== true) return [day, { isOpen: false }];
      return [
        day,
        {
          isOpen: true,
          openTime: typeof item.openTime === "string" ? item.openTime : undefined,
          closeTime: typeof item.closeTime === "string" ? item.closeTime : undefined,
        },
      ];
    }),
  ) as WeeklyOpeningHours;
}

function formatDayRange(day: OpeningHoursDay): string {
  const overnight = day.openTime && day.closeTime && day.closeTime <= day.openTime;
  return `${day.openTime}–${day.closeTime}${overnight ? " (+1d)" : ""}`;
}

export function formatOpeningHours(hours: WeeklyOpeningHours | null): string {
  if (!hours) return "No opening hours configured";
  const values = openingHoursDays.map((day) => hours[day]);
  if (values.every((day) => !day.isOpen)) return "Closed all week";
  const first = values[0];
  if (first.isOpen && values.every((day) => day.isOpen && day.openTime === first.openTime && day.closeTime === first.closeTime))
    return `Daily ${formatDayRange(first)}`;
  return openingHoursDays
    .map((day) => `${dayLabel(day).slice(0, 3)} ${hours[day].isOpen ? formatDayRange(hours[day]) : "Closed"}`)
    .join(" · ");
}

export function OpeningHoursEditor({ value, onChange }: { value?: string; onChange: (value: string) => void }) {
  const hours = parseOpeningHours(value) ?? defaultWeeklyOpeningHours();
  const updateDay = (day: (typeof openingHoursDays)[number], update: Partial<OpeningHoursDay>) => {
    const current = hours[day];
    const next = { ...current, ...update };
    if (!next.isOpen) {
      delete next.openTime;
      delete next.closeTime;
    }
    onChange(serializeOpeningHours({ ...hours, [day]: next }));
  };

  return (
    <div className="grid gap-3">
      <div>
        <Label>Weekly opening hours</Label>
        <p className="text-xs text-muted-foreground">
          Set the recurring hours for this branch. A closing time earlier than the opening time means the branch closes after midnight.
        </p>
      </div>
      {openingHoursDays.map((day) => {
        const entry = hours[day];
        const valid = isValidOpeningHoursDay(entry);
        return (
          <div className="grid grid-cols-[minmax(92px,1fr)_auto_minmax(88px,1fr)_minmax(88px,1fr)] items-center gap-2" key={day}>
            <span className="text-sm font-medium">{dayLabel(day)}</span>
            <label className="flex items-center gap-1.5 text-sm">
              <input type="checkbox" checked={entry.isOpen} onChange={(event) => updateDay(day, event.target.checked ? { isOpen: true, openTime: "09:00", closeTime: "22:00" } : { isOpen: false })} />
              Open
            </label>
            <Input aria-label={`${dayLabel(day)} opening time`} type="time" value={entry.openTime ?? ""} disabled={!entry.isOpen} onChange={(event) => updateDay(day, { openTime: event.target.value })} className={entry.isOpen && !valid ? "border-destructive" : undefined} />
            <Input aria-label={`${dayLabel(day)} closing time`} type="time" value={entry.closeTime ?? ""} disabled={!entry.isOpen} onChange={(event) => updateDay(day, { closeTime: event.target.value })} className={entry.isOpen && !valid ? "border-destructive" : undefined} />
          </div>
        );
      })}
      {!isValidWeeklyOpeningHours(hours) && (
        <p className="text-sm text-destructive">Each open day needs valid opening and closing times (they cannot be identical).</p>
      )}
    </div>
  );
}
