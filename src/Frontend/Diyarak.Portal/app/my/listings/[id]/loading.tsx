export default function Loading() {
  return (
    <div className="container section narrow" role="status" aria-busy="true" aria-label="جارٍ التحميل">
      <div className="skeleton-page">
        <div className="skeleton skeleton-text short" />
        <div className="skeleton skeleton-title" />
        <div className="skeleton skeleton-text" />
        <div className="skeleton skeleton-text short" />
        <div className="skeleton" style={{ height: "12rem" }} />
        <div className="skeleton-grid">
          {Array.from({ length: 3 }, (_, i) => (
            <div key={i} className="skeleton-card">
              <div className="skeleton skeleton-image" />
            </div>
          ))}
        </div>
      </div>
    </div>
  );
}
