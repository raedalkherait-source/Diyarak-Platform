export default function Loading() {
  return (
    <div className="container section narrow" role="status" aria-busy="true" aria-label="جارٍ التحميل">
      <div className="skeleton-page">
        <div className="skeleton skeleton-text short" />
        <div className="skeleton skeleton-title" />
        <div className="skeleton skeleton-text" />
        <div className="skeleton skeleton-text" />
        <div className="skeleton skeleton-text short" />
      </div>
    </div>
  );
}
