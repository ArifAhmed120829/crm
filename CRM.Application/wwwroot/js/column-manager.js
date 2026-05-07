// Column Manager for Tabulator Tables with User Preferences
// Saves column visibility settings per user and table

class ColumnManager {
    constructor(table, tableIdentifier, urls) {
        this.table = table;
        this.tableIdentifier = tableIdentifier;
        this.dropdownId = `column-toggles-container`;
        this.pendingChanges = {};
        // urls passed from the view using @Url.Action
        this.urls = urls || {
            get: `/api/UserTableFilter/${tableIdentifier}`,
            save: `/api/UserTableFilter`,
            delete: `/api/UserTableFilter/${tableIdentifier}`
        };
    }

    async loadSettings() {
        try {
            const response = await $.get(this.urls.get);
            if (response.filterSettings) {
                const settings = JSON.parse(response.filterSettings);
                this.applySettings(settings);
                // Repopulate to sync toggle states with actual column visibility
                this.populateColumnList();
            }
        } catch (error) {
            console.log('No saved column settings found, using defaults');
        }
    }

    async saveSettings(settings) {
        try {
            await $.ajax({
                url: this.urls.save,
                type: 'POST',
                contentType: 'application/json',
                data: JSON.stringify({
                    tableIdentifier: this.tableIdentifier,
                    filterSettings: JSON.stringify(settings)
                })
            });
            toastr.success('Column settings saved');
        } catch (error) {
            console.error('Error saving column settings:', error);
            toastr.error('Failed to save column settings');
        }
    }

    applySettings(settings) {
        const columns = this.table.getColumns();
        columns.forEach(column => {
            const field = column.getField();
            if (settings[field] !== undefined) {
                if (settings[field]) {
                    column.show();
                } else {
                    column.hide();
                }
            }
        });
    }

    getCurrentSettings() {
        const settings = {};
        const columns = this.table.getColumns();
        columns.forEach(column => {
            const field = column.getField();
            if (field && field !== 'rowSelection') { // Don't save selection column
                settings[field] = column.isVisible();
            }
        });
        return settings;
    }

    populateColumnList() {
        const columns = this.table.getColumns();
        const listContainer = $(`#${this.dropdownId}`);
        
        // Clear existing items except the header
        listContainer.find('li:not(:first)').remove();

        columns.forEach(column => {
            const field = column.getField();
            const definition = column.getDefinition();
            
            // Skip row selection, action, and untitled/fieldless columns
            if (field === 'rowSelection' || definition.title === 'Action' || field === 'actions' || definition.hideFromColumnManager || !definition.title || !field) {
                return;
            }

            const title = definition.title || field;
            const isVisible = column.isVisible();
            const checkboxId = `col_${this.tableIdentifier}_${field}`;

            const toggleHtml = `
                <li class="mb-2">
                    <div class="form-check form-switch">
                        <input class="form-check-input column-toggle-checkbox" type="checkbox" role="switch" 
                               id="${checkboxId}" 
                               data-field="${field}"
                               ${isVisible ? 'checked' : ''} 
                               style="cursor: pointer;">
                        <label class="form-check-label text-truncate d-block" for="${checkboxId}" 
                               style="cursor: pointer; max-width: 180px;" title="${title}">
                            ${title}
                        </label>
                    </div>
                </li>
            `;

            listContainer.append(toggleHtml);
        });

        // Add Save and Reset buttons at the bottom
        const buttonsHtml = `
            <li class="mt-3 pt-3" style="border-top: 1px solid #e5e7eb;">
                <div class="d-flex gap-2">
                    <button type="button" class="btn btn-sm flex-fill" 
                            style="background-color: #f8f9fa; color: #40424C; border: 1px solid #dee2e6; padding: 6px 12px; font-size: 13px;"
                            onclick="columnManager_${this.tableIdentifier}.resetColumns()">
                        Reset
                    </button>
                    <button type="button" class="btn btn-sm text-white flex-fill" 
                            style="background-color: #262626; padding: 6px 12px; font-size: 13px;"
                            onclick="columnManager_${this.tableIdentifier}.saveCurrentState()">
                        Save
                    </button>
                </div>
            </li>
        `;
        listContainer.append(buttonsHtml);

        // Attach event listeners to checkboxes
        listContainer.find('.column-toggle-checkbox').off('change').on('change', (e) => {
            const field = $(e.target).data('field');
            const show = $(e.target).is(':checked');
            this.toggleColumn(field, show);
        });
    }

    toggleColumn(field, show) {
        const column = this.table.getColumn(field);
        if (column) {
            if (show) {
                column.show();
            } else {
                column.hide();
            }
            // Don't save immediately - wait for user to click Save button
        }
    }

    saveCurrentState() {
        const settings = this.getCurrentSettings();
        this.saveSettings(settings);
    }

    async resetColumns() {
        try {
            // Delete saved settings
            await $.ajax({
                url: this.urls.delete,
                type: 'DELETE'
            });

            // Show all columns except selection and action
            const columns = this.table.getColumns();
            columns.forEach(column => {
                const field = column.getField();
                const definition = column.getDefinition();
                if (field !== 'rowSelection' && definition.title !== 'Action' && field !== 'actions' && !definition.hideFromColumnManager) {
                    column.show();
                }
            });

            // Repopulate to update toggle states
            this.populateColumnList();
            toastr.success('Column settings reset to default');
        } catch (error) {
            console.error('Error resetting column settings:', error);
            toastr.error('Failed to reset column settings');
        }
    }
}

// Helper function to initialize column manager
function initializeColumnManager(table, tableIdentifier, urls) {
    const manager = new ColumnManager(table, tableIdentifier, urls);
    
    // Make it globally accessible with a unique name
    window[`columnManager_${tableIdentifier}`] = manager;
    
    // Load saved settings first, then populate
    manager.loadSettings().then(() => {
        // Populate the dropdown toggles after settings are loaded
        manager.populateColumnList();
    });
    
    return manager;
}
