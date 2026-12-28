import React, { useEffect, useRef, useState } from 'react';
import { maxNameLength } from './names';

/** A name with Rename and Delete buttons. Renaming happens in place: Enter saves and Escape cancels. */
const EditableName: React.FC<{
  name: string;
  /** What the name belongs to, such as "team", for labels. */
  kind: string;
  canRename: boolean;
  canDelete: boolean;
  onRename: (name: string) => Promise<void>;
  onDelete: () => Promise<void>;
  children?: React.ReactNode;
}> = ({ name, kind, canRename, canDelete, onRename, onDelete, children }) => {
  const [draft, setDraft] = useState<string | null>(null);
  const [isSaving, setIsSaving] = useState(false);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const renameButtonRef = useRef<HTMLButtonElement>(null);
  const wasEditingRef = useRef(false);
  const isEditing = canRename && draft !== null;

  useEffect(() => {
    if (wasEditingRef.current && !isEditing) {
      renameButtonRef.current?.focus();
    }
    wasEditingRef.current = isEditing;
  }, [isEditing]);

  const run = async (action: () => Promise<void>) => {
    if (isSaving) {
      return;
    }

    setIsSaving(true);
    setErrorMessage(null);
    try {
      await action();
    } catch (error) {
      setErrorMessage((error as Error).message);
    } finally {
      setIsSaving(false);
    }
  };

  const cancel = () => {
    setDraft(null);
    setErrorMessage(null);
  };

  const handleSave = (event: React.FormEvent) => {
    event.preventDefault();
    const nextName = draft?.trim();
    if (!nextName) {
      return;
    }

    void run(async () => {
      if (nextName !== name) {
        await onRename(nextName);
      }
      setDraft(null);
    });
  };

  const handleDelete = () => {
    if (window.confirm(`Delete ${name}?`)) {
      void run(onDelete);
    }
  };

  return (
    <>
      {isEditing ? (
        <form className="editable-name" onSubmit={handleSave}>
          <input
            aria-label={`New name for ${kind} ${name}`}
            type="text"
            autoFocus
            maxLength={maxNameLength}
            value={draft ?? ''}
            onFocus={(event) => event.target.select()}
            onChange={(event) => setDraft(event.target.value)}
            onKeyDown={(event) => {
              if (event.key === 'Escape') {
                cancel();
              }
            }}
          />
          <div className="editable-name-actions">
            <button type="submit" className="small-button" disabled={isSaving || !draft?.trim()}>Save</button>
            <button type="button" className="secondary-text-button" onClick={cancel}>Cancel</button>
          </div>
        </form>
      ) : (
        <div className="editable-name">
          {children ?? <span>{name}</span>}
          <div className="editable-name-actions">
            {canRename && (
              <button
                ref={renameButtonRef}
                type="button"
                className="secondary-text-button"
                aria-label={`Rename ${kind} ${name}`}
                onClick={() => setDraft(name)}
              >
                Rename
              </button>
            )}
            {canDelete && (
              <button
                type="button"
                className="secondary-text-button danger"
                aria-label={`Delete ${kind} ${name}`}
                disabled={isSaving}
                onClick={handleDelete}
              >
                Delete
              </button>
            )}
          </div>
        </div>
      )}
      {errorMessage && <p className="add-form-message error" role="alert">{errorMessage}</p>}
    </>
  );
};

export default EditableName;
