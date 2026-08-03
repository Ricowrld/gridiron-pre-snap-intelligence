import './globals.css'
import type { Metadata } from 'next'

export const metadata: Metadata = {
  title: 'Gridiron Pre-Snap Intelligence',
  description: 'Review pre-snap film intelligence from sideline footage.',
}

export default function RootLayout({ children }: { children: React.ReactNode }) {
  return (
    <html lang="en">
      <body>{children}</body>
    </html>
  )
}
