import UploadForm from '@/components/upload-form'

export default function HomePage() {
  return (
    <main className="mx-auto flex min-h-screen max-w-5xl flex-col gap-10 px-6 py-12">
      <section className="grid gap-3">
        <h1 className="text-4xl font-bold tracking-tight">
          Gridiron Pre-Snap Intelligence
        </h1>
        <p className="max-w-2xl text-slate-400">
          Upload a sideline clip, calibrate the line of scrimmage and snap frame,
          and get a structured pre-snap breakdown — formation, motion events, receiver
          alignment, and possible flag alerts for human review.
        </p>
        <p className="text-xs text-slate-600">
          All alerts are possible flags for film review only. This tool never produces
          official officiating rulings.
        </p>
      </section>
      <UploadForm />
    </main>
  )
}
