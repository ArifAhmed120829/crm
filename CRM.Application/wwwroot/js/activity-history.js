/**
 * Activity History JavaScript
 * Handles loading and displaying activity edit history
 */

async function showActivityHistory(activityId, activityType, baseUrl) {
    const modal = new bootstrap.Modal(document.getElementById('activityHistoryModal'));
    const spinner = document.getElementById('historyLoadingSpinner');
    const content = document.getElementById('historyContent');
    const timeline = document.getElementById('historyTimeline');
    const emptyMessage = document.getElementById('historyEmptyMessage');
    
    // Show modal with loading state
    spinner.style.display = 'block';
    content.style.display = 'none';
    modal.show();
    
    try {
        const response = await fetch(`${baseUrl}?activityId=${activityId}&activityType=${activityType}`);
        const data = await response.json();
        
        console.log('Activity history response:', data);
        
        if (data.success) {
            spinner.style.display = 'none';
            content.style.display = 'block';
            
            if (data.history.length === 0) {
                emptyMessage.style.display = 'block';
                timeline.innerHTML = '';
            } else {
                emptyMessage.style.display = 'none';
                timeline.innerHTML = renderHistoryTimeline(data.history);
            }
        } else {
            // Log full error details from server
            console.error('Server error details:', data);
            throw new Error(data.error || data.message || 'Failed to load history');
        }
    } catch (error) {
        console.error('Activity history error:', error);
        spinner.style.display = 'none';
        content.style.display = 'block';
        timeline.innerHTML = `<div class="alert alert-danger"><i class="fas fa-exclamation-triangle me-2"></i>Error loading history: ${escapeHtml(error.message)}</div>`;
    }
}

function renderHistoryTimeline(history) {
    return history.map(entry => `
        <div class="history-entry mb-3 pb-3 border-bottom">
            <div class="d-flex justify-content-between align-items-start mb-2">
                <div>
                    <strong>${escapeHtml(entry.changedByUserName)}</strong>
                    <span class="text-muted"> changed </span>
                    <strong>${escapeHtml(entry.fieldName)}</strong>
                </div>
                <small class="text-muted">${escapeHtml(entry.formattedChangedAt)}</small>
            </div>
            <div class="row g-2">
                <div class="col-md-6">
                    <small class="text-muted d-block mb-1">From:</small>
                    <div class="bg-light p-2 rounded" style="word-break: break-word;">${escapeHtml(entry.oldValue || '(empty)')}</div>
                </div>
                <div class="col-md-6">
                    <small class="text-muted d-block mb-1">To:</small>
                    <div class="bg-light p-2 rounded" style="word-break: break-word;">${escapeHtml(entry.newValue || '(empty)')}</div>
                </div>
            </div>
        </div>
    `).join('');
}

function escapeHtml(text) {
    if (!text) return '';
    const div = document.createElement('div');
    div.textContent = text;
    return div.innerHTML;
}
