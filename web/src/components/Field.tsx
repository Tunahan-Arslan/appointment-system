import { useId, type InputHTMLAttributes, type TextareaHTMLAttributes } from 'react'

interface FieldProps extends InputHTMLAttributes<HTMLInputElement> {
  label: string
  error?: string
}

/** Labelled input with an error message linked for screen readers. */
export function Field({ label, error, ...input }: FieldProps) {
  const errorId = useId()
  return (
    <label>
      {label}
      <input {...input} aria-invalid={error ? true : undefined} aria-describedby={error ? errorId : undefined} />
      {error && (
        <span id={errorId} className="field-error">
          {error}
        </span>
      )}
    </label>
  )
}

interface TextAreaProps extends TextareaHTMLAttributes<HTMLTextAreaElement> {
  label: string
}

export function TextAreaField({ label, ...textarea }: TextAreaProps) {
  return (
    <label>
      {label}
      <textarea {...textarea} />
    </label>
  )
}
