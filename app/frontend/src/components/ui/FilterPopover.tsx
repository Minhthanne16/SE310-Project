'use client';

import React, { useEffect, useId, useRef, useState } from 'react';
import { ListFilter, X } from 'lucide-react';

export interface FilterGroup {
  key: string;
  label: string;
  value: string;
  // Lựa chọn đầu tiên là "không lọc".
  options: { value: string; label: string }[];
}

interface FilterPopoverProps {
  groups: FilterGroup[];
  onChange: (key: string, value: string) => void;
  onClear: () => void;
}

// Bộ lọc dùng chung (artboard BoLoc): nút có số bộ lọc đang áp, hộp nổi chọn
// một giá trị mỗi nhóm và chip gỡ từng bộ lọc.
export const FilterPopover: React.FC<FilterPopoverProps> = ({
  groups,
  onChange,
  onClear,
}) => {
  const [open, setOpen] = useState(false);
  const anchorRef = useRef<HTMLDivElement>(null);
  const buttonRef = useRef<HTMLButtonElement>(null);
  const id = useId();
  const active = groups.filter((g) => g.value !== g.options[0]?.value);

  const close = () => {
    setOpen(false);
    buttonRef.current?.focus();
  };

  useEffect(() => {
    if (!open) return;
    anchorRef.current
      ?.querySelector<HTMLInputElement>('input:checked')
      ?.focus();
    const onPointer = (e: Event) => {
      if (!anchorRef.current?.contains(e.target as Node)) setOpen(false);
    };
    document.addEventListener('pointerdown', onPointer);
    return () => document.removeEventListener('pointerdown', onPointer);
  }, [open]);

  return (
    <div className="app-filter">
      <div
        ref={anchorRef}
        className="app-filter-anchor"
        onKeyDown={(e) => {
          if (e.key === 'Escape' && open) {
            e.stopPropagation();
            close();
          }
        }}
        onBlur={(e) => {
          const next = e.relatedTarget as Node | null;
          if (next && !e.currentTarget.contains(next)) setOpen(false);
        }}
      >
        <button
          ref={buttonRef}
          type="button"
          className="app-button app-filter-button"
          aria-haspopup="dialog"
          aria-expanded={open}
          aria-controls={open ? id : undefined}
          aria-label={
            active.length > 0
              ? `Bộ lọc (${active.length} đang áp dụng)`
              : 'Bộ lọc'
          }
          data-active={active.length > 0}
          onClick={() => setOpen((o) => !o)}
        >
          <ListFilter size={16} strokeWidth={1.8} aria-hidden="true" />
          Bộ lọc
          {active.length > 0 && (
            <span className="app-filter-count" aria-hidden="true">
              {active.length}
            </span>
          )}
        </button>
        {open && (
          <div
            id={id}
            role="dialog"
            aria-label="Bộ lọc"
            className="app-filter-popover"
          >
            {groups.map((group) => (
              <fieldset key={group.key} className="app-filter-group">
                <legend>{group.label}</legend>
                {group.options.map((option) => (
                  <label key={option.value} className="app-filter-option">
                    <input
                      type="radio"
                      name={`${id}-${group.key}`}
                      checked={group.value === option.value}
                      onChange={() => onChange(group.key, option.value)}
                    />
                    {option.label}
                  </label>
                ))}
              </fieldset>
            ))}
            <div className="app-filter-footer">
              <button
                type="button"
                className="app-filter-clear"
                onClick={onClear}
              >
                Xóa lọc
              </button>
              <button
                type="button"
                className="app-button app-button-primary app-button-small"
                onClick={close}
              >
                Xong
              </button>
            </div>
          </div>
        )}
      </div>
      {active.map((group) => (
        <span key={group.key} className="app-filter-chip">
          {`${group.label}: ${group.options.find((o) => o.value === group.value)?.label ?? group.value}`}
          <button
            type="button"
            aria-label={`Bỏ lọc ${group.label}`}
            onClick={() => {
              onChange(group.key, group.options[0].value);
              buttonRef.current?.focus();
            }}
          >
            <X size={16} strokeWidth={1.8} aria-hidden="true" />
          </button>
        </span>
      ))}
    </div>
  );
};
