import type { ButtonHTMLAttributes, InputHTMLAttributes, ReactNode } from 'react'

export function Card({ title, actions, children }: { title: string; actions?: ReactNode; children: ReactNode }) {
  return (
    <section className="space-y-4 rounded-2xl border border-kofiyeh-cream/10 p-5">
      <header className="flex flex-wrap items-center justify-between gap-3">
        <h2 className="text-lg font-bold text-kofiyeh-cream">{title}</h2>
        {actions}
      </header>
      {children}
    </section>
  )
}

type Tone = 'primary' | 'ghost' | 'danger'
const tones: Record<Tone, string> = {
  primary: 'bg-shemagh-red text-kofiyeh-cream hover:brightness-110',
  ghost: 'border border-kofiyeh-cream/20 text-kofiyeh-cream hover:bg-kofiyeh-cream/5',
  danger: 'border border-shemagh-red/50 text-shemagh-red hover:bg-shemagh-red/10',
}

export function Button({ tone = 'ghost', className = '', ...props }: ButtonHTMLAttributes<HTMLButtonElement> & { tone?: Tone }) {
  return (
    <button
      type="button"
      className={`rounded-lg px-3 py-1.5 text-sm font-medium transition disabled:cursor-not-allowed disabled:opacity-40 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-brass ${tones[tone]} ${className}`}
      {...props}
    />
  )
}

export function Field({ label, ...props }: InputHTMLAttributes<HTMLInputElement> & { label: string }) {
  return (
    <label className="grid gap-1 text-sm">
      <span className="text-kofiyeh-cream/70">{label}</span>
      <input
        className="rounded-lg border border-kofiyeh-cream/15 bg-transparent px-3 py-2 text-kofiyeh-cream outline-none focus:border-brass"
        {...props}
      />
    </label>
  )
}

export function ErrorText({ children }: { children: ReactNode }) {
  return children ? (
    <p role="alert" className="text-sm text-shemagh-red">
      {children}
    </p>
  ) : null
}

export function Muted({ children }: { children: ReactNode }) {
  return <p className="text-sm text-kofiyeh-cream/50">{children}</p>
}

export const selectClass =
  'rounded-lg border border-kofiyeh-cream/15 bg-thobe-black px-3 py-2 text-sm text-kofiyeh-cream outline-none focus:border-brass'
