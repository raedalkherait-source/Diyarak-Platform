/** Asks about an address that looks mistyped, before a code goes to somebody else or to nobody (ADR-0301). */
export function EmailSuggestion({ email, disabled }: { email: string; disabled?: boolean }) {
  return (
    <>
      <p className="notice" role="alert">
        هل تقصد <bdi className="address" dir="ltr" translate="no">{email}</bdi>؟ لم نرسل الرمز بعد.
      </p>
      <button className="button" type="submit" name="intent" value="meant" disabled={disabled}>نعم، أرسله إلى هذا العنوان</button>
      <button className="button secondary" type="submit" name="intent" value="typed" disabled={disabled}>لا، أرسله كما كتبته</button>
    </>
  );
}
