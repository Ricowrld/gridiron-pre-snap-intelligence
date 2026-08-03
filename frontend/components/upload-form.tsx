"use client"

import { useState } from 'react'
import type { PlayReport } from '@/types/play'

const API_BASE = process.env.NEXT_PUBLIC_API_BASE ?? 'http://localhost:8000/api'

export default function UploadForm() {
  const [file, setFile] = useState<File | null>(null)
  const [report, setReport] = useState<PlayReport | null>(null)
  const [loading, setLoading] = useState(false)

  const onSubmit = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    if (!file) return

    const formData = new FormData()
    formData.append('video', file)
    setLoading(true)

    try {
      const response = await fetch(`${API_BASE}/plays/analyse`, {
        method: 'POST',
        body: formData,
      })
      const data = (await response.json()) as PlayReport
      setReport(data)
    } finally {
      setLoading(false)
    }
  }

  return (
    <section className="grid gap-6 rounded-2xl border border-slate-800 bg-slate-900/70 p-6">
      <form className="grid gap-4" onSubmit={onSubmit}>
        <input
          type="file"
          accept="video/mp4,video/quicktime,.mov"
          onChange={(event) => setFile(event.target.files?.[0] ?? null)}
          className="block w-full rounded-lg border border-slate-700 bg-slate-950 p-3"
        />
        <button
          type="submit"
          disabled={!file || loading}
          className="rounded-lg bg-emerald-500 px-4 py-2 font-semibold text-slate-950 disabled:opacity-50"
        >
          {loading ? 'Analysing...' : 'Upload and analyse'}
        </button>
      </form>

      {report && (
        <div className="grid gap-3 rounded-xl border border-slate-800 bg-slate-950/60 p-4 text-sm">
          <div>Play ID: {report.play_id}</div>
          <div>
            Formation: {report.formation.label} ({report.formation.confidence.toFixed(2)})
          </div>
          <div>Target receiver track: {report.target_receiver.track_id ?? 'N/A'}</div>
          <div>Motion type: {report.motion_event.motion_type ?? 'unknown'}</div>
          <div>
            Alerts: {report.alerts.map((alert) => `${alert.type} (${alert.confidence.toFixed(2)})`).join(', ')}
          </div>
        </div>
      )}
    </section>
  )
}
