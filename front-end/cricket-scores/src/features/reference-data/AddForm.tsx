import React, { useId, useRef, useState } from 'react';
import { maxNameLength } from './names';

/** Adds something by name. Stays ready for the next one, and keeps what was typed if saving fails. */
const AddForm: React.FC<{
  canEdit: boolean;
  label: string;
  buttonLabel: string;
  placeholder?: string;
  /** Takes one name per line instead of a single name. */
  multiline?: boolean;
  hint?: string;
  /** Resolves to a message that confirms what was added. */
  onAdd: (text: string) => Promise<string>;
}> = ({ canEdit, label, buttonLabel, placeholder, multiline = false, hint, onAdd }) => {
  const [text, setText] = useState('');
  const [isSaving, setIsSaving] = useState(false);
  const [message, setMessage] = useState<string | null>(null);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const inputRef = useRef<HTMLInputElement & HTMLTextAreaElement>(null);
  const hintId = useId();

  // Hidden rather than unmounted, so typed names survive having to sign in again.
  if (!canEdit) {
    return null;
  }

  const handleSubmit = async (event: React.FormEvent) => {
    event.preventDefault();
    if (isSaving || !text.trim()) {
      return;
    }

    setIsSaving(true);
    setMessage(null);
    setErrorMessage(null);
    try {
      setMessage(await onAdd(text.trim()));
      setText('');
    } catch (error) {
      setErrorMessage((error as Error).message);
    } finally {
      setIsSaving(false);
      inputRef.current?.focus();
    }
  };

  const fieldProps = {
    ref: inputRef,
    value: text,
    placeholder,
    'aria-describedby': hint ? hintId : undefined,
    onChange: (event: React.ChangeEvent<HTMLInputElement | HTMLTextAreaElement>) => setText(event.target.value)
  };

  return (
    <form className="add-form" onSubmit={handleSubmit}>
      <label>
        {label}
        {multiline ? <textarea rows={4} {...fieldProps} /> : <input type="text" maxLength={maxNameLength} {...fieldProps} />}
      </label>
      {hint && <p id={hintId} className="add-form-hint">{hint}</p>}
      <button type="submit" disabled={isSaving || !text.trim()}>{buttonLabel}</button>
      {message && <p className="add-form-message" role="status">{message}</p>}
      {errorMessage && <p className="add-form-message error" role="alert">{errorMessage}</p>}
    </form>
  );
};

export default AddForm;
