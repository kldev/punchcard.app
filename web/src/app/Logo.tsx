/** Punch card mark: a card with a clipped corner and punched holes, drawn as plain geometry. */
export function Logo({ className }: { className?: string }) {
  return (
    <svg viewBox="0 0 24 24" aria-hidden className={className}>
      <path d="M6 3h14a1 1 0 0 1 1 1v16a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V6z" fill="currentColor" />
      {[7, 11, 15].map((y) =>
        [7, 11, 15, 18].map((x, i) => ((x + y + i) % 3 === 0 ? null : <rect key={`${x}-${y}`} x={x} y={y} width="1.6" height="2.6" rx="0.4" className="fill-signal" />)),
      )}
    </svg>
  )
}
