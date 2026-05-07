// Persona Modal Functions
let frustrationCounter = 1;
let subtitleCounters = {};
let toolCounter = 1;
let isViewMode = false;

function openPersonaModal(personaId = null, viewMode = false) {
    document.getElementById('personaModalOverlay').style.display = 'block';
    document.getElementById('personaModal').style.display = 'flex';
    document.body.style.overflow = 'hidden';
    
    isViewMode = viewMode;
    
    if (personaId) {
        loadPersonaData(personaId, viewMode);
    } else {
        resetPersonaForm();
        setEditMode();
    }
}

function setViewMode() {
    isViewMode = true;
    
    // Disable all input fields
    document.querySelectorAll('#personaForm input, #personaForm textarea').forEach(input => {
        input.disabled = true;
        input.style.backgroundColor = '#f9fafb';
        input.style.cursor = 'not-allowed';
    });
    
    // Hide all action buttons (add/remove buttons for frustrations and tools)
    document.querySelectorAll('.frustration-actions, .subtitle-actions, .tool-actions, .photo-edit-btn').forEach(el => {
        el.style.display = 'none';
    });
    
    // Disable star ratings
    document.querySelectorAll('.star-rating i').forEach(star => {
        star.style.cursor = 'not-allowed';
        star.style.pointerEvents = 'none';
    });
    
    // Update footer buttons
    const footer = document.querySelector('.persona-modal-footer');
    footer.innerHTML = `
        <button type="button" class="btn-modal-cancel" onclick="closePersonaModal()">Close</button>
        <button type="button" class="btn-modal-save" onclick="switchToEditMode()">Edit Persona</button>
    `;
}

function setEditMode() {
    isViewMode = false;
    
    // Enable all input fields
    document.querySelectorAll('#personaForm input, #personaForm textarea').forEach(input => {
        // Don't enable readonly fields (company info)
        if (!input.hasAttribute('readonly')) {
            input.disabled = false;
            input.style.backgroundColor = '';
            input.style.cursor = '';
        }
    });
    
    // Show all action buttons
    document.querySelectorAll('.frustration-actions, .subtitle-actions, .tool-actions, .photo-edit-btn').forEach(el => {
        el.style.display = '';
    });
    
    // Enable star ratings
    document.querySelectorAll('.star-rating i').forEach(star => {
        star.style.cursor = 'pointer';
        star.style.pointerEvents = '';
    });
    
    // Restore footer buttons
    const footer = document.querySelector('.persona-modal-footer');
    footer.innerHTML = `
        <button type="button" class="btn-modal-cancel" onclick="closePersonaModal()">Cancel</button>
        <button type="button" class="btn-modal-save-new" onclick="savePersona(true)">Save & New</button>
        <button type="button" class="btn-modal-save" onclick="savePersona(false)">Save</button>
    `;
}

function switchToEditMode() {
    setEditMode();
}

function closePersonaModal() {
    document.getElementById('personaModalOverlay').style.display = 'none';
    document.getElementById('personaModal').style.display = 'none';
    document.body.style.overflow = 'auto';
}

function resetPersonaForm() {
    document.getElementById('personaForm').reset();
    document.getElementById('personaId').value = '';
    document.getElementById('personaPhotoPreview').innerHTML = '<i class="ph ph-user"></i>';
    
    // Reset star ratings
    document.querySelectorAll('.star-rating').forEach(rating => {
        rating.dataset.rating = '0';
        rating.querySelectorAll('i').forEach(star => {
            if (!star.classList.contains('rating-count')) {
                star.classList.remove('filled');
            }
        });
        rating.querySelector('.rating-count').textContent = '(0)';
    });
    
    // Reset frustrations to one item
    frustrationCounter = 1;
    subtitleCounters = { 0: 1 };
    const frustrationsContainer = document.getElementById('frustrationsContainer');
    frustrationsContainer.innerHTML = `
        <div class="frustration-item" data-frustration-id="0">
            <div class="frustration-title-row">
                <span class="frustration-title-label">Title Name :</span>
                <input type="text" class="frustration-title-input" placeholder="Complex Interface" />
                <div class="frustration-actions">
                    <i class="ph ph-plus add-frustration-btn" title="Add Frustration"></i>
                    <i class="ph ph-trash remove-frustration-btn" title="Remove Frustration"></i>
                </div>
            </div>
            <div class="frustration-subtitles">
                <div class="frustration-subtitle-row" data-subtitle-id="0">
                    <span class="frustration-subtitle-label">Sub Title :</span>
                    <input type="text" class="frustration-subtitle-input" placeholder="The system is too complicated — I can't find what I need quickly." />
                    <div class="subtitle-actions">
                        <i class="ph ph-plus add-subtitle-btn" title="Add Subtitle"></i>
                        <i class="ph ph-trash remove-subtitle-btn" title="Remove Subtitle"></i>
                    </div>
                </div>
            </div>
        </div>
    `;
    
    // Reset tools to one item
    toolCounter = 1;
    const toolsContainer = document.getElementById('toolsContainer');
    toolsContainer.innerHTML = `
        <div class="tool-item" data-tool-id="0">
            <span class="tool-label">Name :</span>
            <input type="text" class="tool-input" placeholder="The system is too complicated — I can't find what I need quickly." />
            <div class="tool-actions">
                <i class="ph ph-plus add-tool-btn" title="Add Tool"></i>
                <i class="ph ph-trash remove-tool-btn" title="Remove Tool"></i>
            </div>
        </div>
    `;
}

// Star Rating Handler
document.addEventListener('DOMContentLoaded', function() {
    // Initialize subtitle counters
    subtitleCounters = { 0: 1 };
    
    // Star rating click handler
    document.addEventListener('click', function(e) {
        const star = e.target.closest('.star-rating i:not(.rating-count)');
        if (star && star.dataset.value) {
            const rating = star.closest('.star-rating');
            const value = parseInt(star.dataset.value);
            rating.dataset.rating = value;
            
            // Update visual stars
            rating.querySelectorAll('i').forEach(s => {
                if (s.classList.contains('rating-count')) return;
                if (parseInt(s.dataset.value) <= value) {
                    s.classList.add('filled');
                } else {
                    s.classList.remove('filled');
                }
            });
            
            // Update count
            rating.querySelector('.rating-count').textContent = `(${value})`;
        }
        
        // Add frustration
        if (e.target.closest('.add-frustration-btn')) {
            addFrustration();
        }
        
        // Remove frustration
        if (e.target.closest('.remove-frustration-btn')) {
            const frustrationItem = e.target.closest('.frustration-item');
            const container = document.getElementById('frustrationsContainer');
            if (container.querySelectorAll('.frustration-item').length > 1) {
                frustrationItem.remove();
            } else {
                Swal.fire({
                    icon: 'warning',
                    title: 'Cannot Remove',
                    text: 'At least one frustration is required',
                    confirmButtonColor: '#000'
                });
            }
        }
        
        // Add subtitle
        if (e.target.closest('.add-subtitle-btn')) {
            const frustrationItem = e.target.closest('.frustration-item');
            const frustrationId = frustrationItem.dataset.frustrationId;
            addSubtitle(frustrationId);
        }
        
        // Remove subtitle
        if (e.target.closest('.remove-subtitle-btn')) {
            const subtitleRow = e.target.closest('.frustration-subtitle-row');
            const subtitlesContainer = subtitleRow.closest('.frustration-subtitles');
            if (subtitlesContainer.querySelectorAll('.frustration-subtitle-row').length > 1) {
                subtitleRow.remove();
            } else {
                Swal.fire({
                    icon: 'warning',
                    title: 'Cannot Remove',
                    text: 'At least one subtitle is required',
                    confirmButtonColor: '#000'
                });
            }
        }
        
        // Add tool
        if (e.target.closest('.add-tool-btn')) {
            addTool();
        }
        
        // Remove tool
        if (e.target.closest('.remove-tool-btn')) {
            const toolItem = e.target.closest('.tool-item');
            const container = document.getElementById('toolsContainer');
            if (container.querySelectorAll('.tool-item').length > 1) {
                toolItem.remove();
            } else {
                Swal.fire({
                    icon: 'warning',
                    title: 'Cannot Remove',
                    text: 'At least one tool is required',
                    confirmButtonColor: '#000'
                });
            }
        }
    });
});

// Add new frustration
function addFrustration() {
    const container = document.getElementById('frustrationsContainer');
    const newId = frustrationCounter++;
    subtitleCounters[newId] = 1;
    
    const html = `
        <div class="frustration-item" data-frustration-id="${newId}">
            <div class="frustration-title-row">
                <span class="frustration-title-label">Title Name :</span>
                <input type="text" class="frustration-title-input" placeholder="Complex Interface" />
                <div class="frustration-actions">
                    <i class="ph ph-plus add-frustration-btn" title="Add Frustration"></i>
                    <i class="ph ph-trash remove-frustration-btn" title="Remove Frustration"></i>
                </div>
            </div>
            <div class="frustration-subtitles">
                <div class="frustration-subtitle-row" data-subtitle-id="0">
                    <span class="frustration-subtitle-label">Sub Title :</span>
                    <input type="text" class="frustration-subtitle-input" placeholder="The system is too complicated — I can't find what I need quickly." />
                    <div class="subtitle-actions">
                        <i class="ph ph-plus add-subtitle-btn" title="Add Subtitle"></i>
                        <i class="ph ph-trash remove-subtitle-btn" title="Remove Subtitle"></i>
                    </div>
                </div>
            </div>
        </div>
    `;
    container.insertAdjacentHTML('beforeend', html);
    container.scrollTop = container.scrollHeight;
}

// Add subtitle to a frustration
function addSubtitle(frustrationId) {
    const frustrationItem = document.querySelector(`[data-frustration-id="${frustrationId}"]`);
    const subtitlesContainer = frustrationItem.querySelector('.frustration-subtitles');
    
    if (!subtitleCounters[frustrationId]) {
        subtitleCounters[frustrationId] = 0;
    }
    const newSubtitleId = subtitleCounters[frustrationId]++;
    
    const html = `
        <div class="frustration-subtitle-row" data-subtitle-id="${newSubtitleId}">
            <span class="frustration-subtitle-label">Sub Title :</span>
            <input type="text" class="frustration-subtitle-input" placeholder="The system is too complicated — I can't find what I need quickly." />
            <div class="subtitle-actions">
                <i class="ph ph-plus add-subtitle-btn" title="Add Subtitle"></i>
                <i class="ph ph-trash remove-subtitle-btn" title="Remove Subtitle"></i>
            </div>
        </div>
    `;
    subtitlesContainer.insertAdjacentHTML('beforeend', html);
}

// Collect frustrations data
function collectFrustrations() {
    const frustrations = [];
    document.querySelectorAll('.frustration-item').forEach(item => {
        const title = item.querySelector('.frustration-title-input').value.trim();
        if (title) {
            const subtitles = [];
            item.querySelectorAll('.frustration-subtitle-input').forEach(input => {
                const subtitle = input.value.trim();
                if (subtitle) {
                    subtitles.push(subtitle);
                }
            });
            frustrations.push({
                title: title,
                subtitles: subtitles
            });
        }
    });
    return frustrations.length > 0 ? JSON.stringify(frustrations) : null;
}

// Dynamic Tools
function addTool() {
    const container = document.getElementById('toolsContainer');
    const newId = toolCounter++;
    
    const html = `
        <div class="tool-item" data-tool-id="${newId}">
            <span class="tool-label">Name :</span>
            <input type="text" class="tool-input" placeholder="The system is too complicated — I can't find what I need quickly." />
            <div class="tool-actions">
                <i class="ph ph-plus add-tool-btn" title="Add Tool"></i>
                <i class="ph ph-trash remove-tool-btn" title="Remove Tool"></i>
            </div>
        </div>
    `;
    container.insertAdjacentHTML('beforeend', html);
    container.scrollTop = container.scrollHeight;
}

function collectTools() {
    const tools = [];
    document.querySelectorAll('.tool-input').forEach(input => {
        const value = input.value.trim();
        if (value) {
            tools.push({ name: value });
        }
    });
    return tools.length > 0 ? JSON.stringify(tools) : null;
}

// Save Persona
function savePersona(saveAndNew) {
    const personaId = document.getElementById('personaId').value;
    const clientCompanyId = document.getElementById('personaClientCompanyId').value;
    
    // Validate required fields with visual highlighting
    const requiredFields = [
        { id: 'personaName', name: 'Name' },
        { id: 'personaDesignation', name: 'Designation' },
        { id: 'personaEmail', name: 'Email' },
        { id: 'personaPhone', name: 'Phone' }
    ];

    let missingFields = [];
    let firstMissingField = null;

    requiredFields.forEach(field => {
        const element = document.getElementById(field.id);
        const value = element.value.trim();
        
        if (!value) {
            missingFields.push(field.name);
            
            // Add highlight animation
            element.classList.add('field-required-highlight');
            setTimeout(() => {
                element.classList.remove('field-required-highlight');
            }, 1600);
            
            if (!firstMissingField) {
                firstMissingField = element;
            }
        }
    });

    if (missingFields.length > 0) {
        Swal.fire({
            icon: 'warning',
            title: 'Required Fields Missing',
            html: `Please fill in the following required fields:<br><br><strong>${missingFields.join('<br>')}</strong>`,
            confirmButtonColor: '#111827'
        });
        
        // Scroll to first missing field
        if (firstMissingField) {
            firstMissingField.scrollIntoView({ behavior: 'smooth', block: 'center' });
            setTimeout(() => {
                firstMissingField.focus();
            }, 500);
        }
        
        return;
    }
    
    // Validate email format
    const email = document.getElementById('personaEmail').value.trim();
    const emailRegex = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;
    if (!emailRegex.test(email)) {
        const emailField = document.getElementById('personaEmail');
        emailField.classList.add('field-required-highlight');
        setTimeout(() => {
            emailField.classList.remove('field-required-highlight');
        }, 1600);
        
        Swal.fire({
            icon: 'error',
            title: 'Invalid Email',
            text: 'Please enter a valid email address',
            confirmButtonColor: '#111827'
        });
        emailField.focus();
        return;
    }
    
    // Collect form data
    const goalsText = document.getElementById('personaGoals').value.trim();
    const toolsJson = collectTools();
    const frustrationsJson = collectFrustrations();
    
    const personaData = {
        clientCompanyId: clientCompanyId,
        name: document.getElementById('personaName').value,
        designation: document.getElementById('personaDesignation').value,
        email: document.getElementById('personaEmail').value,
        phone: document.getElementById('personaPhone').value,
        age: document.getElementById('personaAge').value ? parseInt(document.getElementById('personaAge').value) : null,
        location: document.getElementById('personaLocation').value,
        familyStatus: document.getElementById('personaFamilyStatus').value,
        about: document.getElementById('personaAbout').value,
        facebookLink: document.getElementById('personaFacebook').value,
        twitterLink: document.getElementById('personaTwitter').value,
        instagramLink: document.getElementById('personaInstagram').value,
        linkedinLink: document.getElementById('personaLinkedin').value,
        ratingBehaviour: parseInt(document.querySelector('[data-field="behaviour"]').dataset.rating) || 0,
        ratingPayment: parseInt(document.querySelector('[data-field="payment"]').dataset.rating) || 0,
        ratingBuyingCapacity: parseInt(document.querySelector('[data-field="buyingCapacity"]').dataset.rating) || 0,
        ratingOpenToIdea: parseInt(document.querySelector('[data-field="openToIdea"]').dataset.rating) || 0,
        goals: goalsText ? JSON.stringify([{ goal: goalsText }]) : null,
        toolsUses: toolsJson,
        frustrations: frustrationsJson,
        industry: document.getElementById('personaIndustry').value
    };

    const url = personaId ? '/crm/ClientCompany/UpdatePersona' : '/crm/ClientCompany/CreatePersona';
    if (personaId) {
        personaData.id = personaId;
    }
    
    // Log the data being sent for debugging
    console.log('Sending persona data:', personaData);
    
    fetch(url, {
        method: personaId ? 'PUT' : 'POST',
        headers: {
            'Content-Type': 'application/json',
            'X-Requested-With': 'XMLHttpRequest'
        },
        body: JSON.stringify(personaData)
    })
    .then(response => {
        if (!response.ok) {
            throw new Error(`HTTP error! status: ${response.status}`);
        }
        const contentType = response.headers.get("content-type");
        if (!contentType || !contentType.includes("application/json")) {
            return response.text().then(text => {
                console.error('Received non-JSON response:', text.substring(0, 500));
                throw new TypeError("Response was not JSON. Received HTML instead.");
            });
        }
        return response.json();
    })
    .then(data => {
        if (data.success) {
            Swal.fire({
                icon: 'success',
                title: personaId ? 'Persona Updated!' : 'Persona Created!',
                text: data.message,
                confirmButtonColor: '#000',
                timer: 2000,
                showConfirmButton: false
            });
            
            if (saveAndNew) {
                resetPersonaForm();
            } else {
                closePersonaModal();
                
                // Reload personas in all dropdowns, then auto-select the new one
                if (typeof loadPersonasForSelector === 'function') {
                    const newPersonaId = !personaId && data.data ? String(data.data) : null;
                    document.querySelectorAll('.persona-selector').forEach(selector => {
                        loadPersonasForSelector(selector).then(() => {
                            // Auto-select the newly created persona
                            if (newPersonaId) {
                                for (let i = 0; i < selector.options.length; i++) {
                                    if (selector.options[i].value === newPersonaId) {
                                        selector.selectedIndex = i;
                                        // Trigger change to fill contact fields
                                        selector.dispatchEvent(new Event('change'));
                                        break;
                                    }
                                }
                            }
                        });
                    });
                }
                
                // If there's a pending row (from "Create New Persona" option), fill it with the new persona data
                if (window.pendingPersonaRow && !personaId) {
                    const row = window.pendingPersonaRow;
                    const nameInput = row.querySelector('.contact-name');
                    const designationInput = row.querySelector('.contact-designation');
                    const emailInput = row.querySelector('.contact-email');
                    const phoneInput = row.querySelector('.contact-phone');
                    
                    if (nameInput) nameInput.value = personaData.name;
                    if (designationInput) designationInput.value = personaData.designation;
                    if (emailInput) emailInput.value = personaData.email;
                    if (phoneInput) phoneInput.value = personaData.phone;
                    
                    window.pendingPersonaRow = null;
                }
                
                // Reload the page only if we're on the ClientCompany Details page
                if (window.location.pathname.includes('/ClientCompany/Details')) {
                    setTimeout(() => {
                        window.location.reload();
                    }, 1500);
                }
            }
        } else {
            Swal.fire({
                icon: 'error',
                title: 'Error',
                text: data.message,
                confirmButtonColor: '#000'
            });
        }
    })
    .catch(error => {
        console.error('Error saving persona:', error);
        Swal.fire({
            icon: 'error',
            title: 'Error',
            text: 'An error occurred while saving the persona. Please check the console for details.',
            confirmButtonColor: '#000'
        });
    });
}

// Load Persona Data for Editing or Viewing
function loadPersonaData(personaId, viewMode = false) {
    fetch(`/crm/ClientCompany/GetPersona?id=${personaId}`, {
        headers: {
            'X-Requested-With': 'XMLHttpRequest'
        }
    })
        .then(response => {
            if (!response.ok) {
                throw new Error(`HTTP error! status: ${response.status}`);
            }
            const contentType = response.headers.get("content-type");
            if (!contentType || !contentType.includes("application/json")) {
                throw new TypeError("Response was not JSON");
            }
            return response.json();
        })
        .then(result => {
            if (result.success) {
                const persona = result.data;
                document.getElementById('personaId').value = persona.id;
                document.getElementById('personaName').value = persona.name || '';
                document.getElementById('personaDesignation').value = persona.designation || '';
                document.getElementById('personaEmail').value = persona.email || '';
                document.getElementById('personaPhone').value = persona.phone || '';
                document.getElementById('personaAge').value = persona.age || '';
                document.getElementById('personaLocation').value = persona.location || '';
                document.getElementById('personaFamilyStatus').value = persona.familyStatus || '';
                document.getElementById('personaAbout').value = persona.about || '';
                document.getElementById('personaFacebook').value = persona.facebookLink || '';
                document.getElementById('personaTwitter').value = persona.twitterLink || '';
                document.getElementById('personaInstagram').value = persona.instagramLink || '';
                document.getElementById('personaLinkedin').value = persona.linkedinLink || '';
                document.getElementById('personaIndustry').value = persona.industry || '';
                
                // Parse and set goals
                if (persona.goals) {
                    try {
                        const goalsArray = JSON.parse(persona.goals);
                        if (goalsArray.length > 0 && goalsArray[0].goal) {
                            document.getElementById('personaGoals').value = goalsArray[0].goal;
                        }
                    } catch (e) {
                        console.error('Error parsing goals:', e);
                        document.getElementById('personaGoals').value = '';
                    }
                } else {
                    document.getElementById('personaGoals').value = '';
                }
                
                // Set ratings
                setRating('behaviour', persona.ratingBehaviour || 0);
                setRating('payment', persona.ratingPayment || 0);
                setRating('buyingCapacity', persona.ratingBuyingCapacity || 0);
                setRating('openToIdea', persona.ratingOpenToIdea || 0);
                
                // Load frustrations
                const frustrationsContainer = document.getElementById('frustrationsContainer');
                frustrationsContainer.innerHTML = '';
                if (persona.frustrations) {
                    try {
                        const frustrations = JSON.parse(persona.frustrations);
                        frustrationCounter = 0;
                        subtitleCounters = {};
                        
                        frustrations.forEach((frustration, fIndex) => {
                            const frustrationId = frustrationCounter++;
                            subtitleCounters[frustrationId] = 0;
                            
                            let subtitlesHtml = '';
                            if (frustration.subtitles && frustration.subtitles.length > 0) {
                                frustration.subtitles.forEach((subtitle, sIndex) => {
                                    const subtitleId = subtitleCounters[frustrationId]++;
                                    subtitlesHtml += `
                                        <div class="frustration-subtitle-row" data-subtitle-id="${subtitleId}">
                                            <span class="frustration-subtitle-label">Sub Title :</span>
                                            <input type="text" class="frustration-subtitle-input" value="${subtitle}" placeholder="The system is too complicated — I can't find what I need quickly." />
                                            <div class="subtitle-actions">
                                                <i class="ph ph-plus add-subtitle-btn" title="Add Subtitle"></i>
                                                <i class="ph ph-trash remove-subtitle-btn" title="Remove Subtitle"></i>
                                            </div>
                                        </div>
                                    `;
                                });
                            } else {
                                subtitlesHtml = `
                                    <div class="frustration-subtitle-row" data-subtitle-id="0">
                                        <span class="frustration-subtitle-label">Sub Title :</span>
                                        <input type="text" class="frustration-subtitle-input" placeholder="The system is too complicated — I can't find what I need quickly." />
                                        <div class="subtitle-actions">
                                            <i class="ph ph-plus add-subtitle-btn" title="Add Subtitle"></i>
                                            <i class="ph ph-trash remove-subtitle-btn" title="Remove Subtitle"></i>
                                        </div>
                                    </div>
                                `;
                                subtitleCounters[frustrationId] = 1;
                            }
                            
                            const html = `
                                <div class="frustration-item" data-frustration-id="${frustrationId}">
                                    <div class="frustration-title-row">
                                        <span class="frustration-title-label">Title Name :</span>
                                        <input type="text" class="frustration-title-input" value="${frustration.title}" placeholder="Complex Interface" />
                                        <div class="frustration-actions">
                                            <i class="ph ph-plus add-frustration-btn" title="Add Frustration"></i>
                                            <i class="ph ph-trash remove-frustration-btn" title="Remove Frustration"></i>
                                        </div>
                                    </div>
                                    <div class="frustration-subtitles">
                                        ${subtitlesHtml}
                                    </div>
                                </div>
                            `;
                            frustrationsContainer.insertAdjacentHTML('beforeend', html);
                        });
                    } catch (e) {
                        console.error('Error parsing frustrations:', e);
                        resetFrustrations();
                    }
                } else {
                    resetFrustrations();
                }
                
                // Load tools
                const toolsContainer = document.getElementById('toolsContainer');
                toolsContainer.innerHTML = '';
                if (persona.toolsUses) {
                    try {
                        const tools = JSON.parse(persona.toolsUses);
                        toolCounter = 0;
                        tools.forEach((tool, index) => {
                            const toolId = toolCounter++;
                            const html = `
                                <div class="tool-item" data-tool-id="${toolId}">
                                    <span class="tool-label">Name :</span>
                                    <input type="text" class="tool-input" value="${tool.name}" placeholder="The system is too complicated — I can't find what I need quickly." />
                                    <div class="tool-actions">
                                        <i class="ph ph-plus add-tool-btn" title="Add Tool"></i>
                                        <i class="ph ph-trash remove-tool-btn" title="Remove Tool"></i>
                                    </div>
                                </div>
                            `;
                            toolsContainer.insertAdjacentHTML('beforeend', html);
                        });
                    } catch (e) {
                        console.error('Error parsing tools:', e);
                        resetTools();
                    }
                } else {
                    resetTools();
                }
                
                // Apply view mode if requested
                if (viewMode) {
                    setViewMode();
                } else {
                    setEditMode();
                }
            } else {
                Swal.fire({
                    icon: 'error',
                    title: 'Error',
                    text: 'Error loading persona: ' + result.message,
                    confirmButtonColor: '#000'
                });
            }
        })
        .catch(error => {
            console.error('Error loading persona:', error);
            Swal.fire({
                icon: 'error',
                title: 'Error',
                text: 'An error occurred while loading the persona. Please check console for details.',
                confirmButtonColor: '#000'
            });
            closePersonaModal();
        });
}

function resetFrustrations() {
    frustrationCounter = 1;
    subtitleCounters = { 0: 1 };
    const frustrationsContainer = document.getElementById('frustrationsContainer');
    frustrationsContainer.innerHTML = `
        <div class="frustration-item" data-frustration-id="0">
            <div class="frustration-title-row">
                <span class="frustration-title-label">Title Name :</span>
                <input type="text" class="frustration-title-input" placeholder="Complex Interface" />
                <div class="frustration-actions">
                    <i class="ph ph-plus add-frustration-btn" title="Add Frustration"></i>
                    <i class="ph ph-trash remove-frustration-btn" title="Remove Frustration"></i>
                </div>
            </div>
            <div class="frustration-subtitles">
                <div class="frustration-subtitle-row" data-subtitle-id="0">
                    <span class="frustration-subtitle-label">Sub Title :</span>
                    <input type="text" class="frustration-subtitle-input" placeholder="The system is too complicated — I can't find what I need quickly." />
                    <div class="subtitle-actions">
                        <i class="ph ph-plus add-subtitle-btn" title="Add Subtitle"></i>
                        <i class="ph ph-trash remove-subtitle-btn" title="Remove Subtitle"></i>
                    </div>
                </div>
            </div>
        </div>
    `;
}

function resetTools() {
    toolCounter = 1;
    const toolsContainer = document.getElementById('toolsContainer');
    toolsContainer.innerHTML = `
        <div class="tool-item" data-tool-id="0">
            <span class="tool-label">Name :</span>
            <input type="text" class="tool-input" placeholder="The system is too complicated — I can't find what I need quickly." />
            <div class="tool-actions">
                <i class="ph ph-plus add-tool-btn" title="Add Tool"></i>
                <i class="ph ph-trash remove-tool-btn" title="Remove Tool"></i>
            </div>
        </div>
    `;
}

function setRating(field, value) {
    const rating = document.querySelector(`[data-field="${field}"]`);
    if (rating) {
        rating.dataset.rating = value;
        rating.querySelectorAll('i').forEach(star => {
            if (star.classList.contains('rating-count')) return;
            if (parseInt(star.dataset.value) <= value) {
                star.classList.add('filled');
            } else {
                star.classList.remove('filled');
            }
        });
        rating.querySelector('.rating-count').textContent = `(${value})`;
    }
}

// Personas List Modal
function openPersonasListModal() {
    document.getElementById('personasListOverlay').style.display = 'block';
    document.getElementById('personasListModal').style.display = 'flex';
    document.body.style.overflow = 'hidden';
    loadPersonasList();
}

function closePersonasListModal() {
    document.getElementById('personasListOverlay').style.display = 'none';
    document.getElementById('personasListModal').style.display = 'none';
    document.body.style.overflow = 'auto';
}

function loadPersonasList() {
    const clientCompanyId = document.getElementById('personaClientCompanyId').value;
    console.log('Loading personas for clientCompanyId:', clientCompanyId);
    
    fetch(`/crm/ClientCompany/GetPersonas?clientCompanyId=${clientCompanyId}`, {
        headers: {
            'X-Requested-With': 'XMLHttpRequest'
        }
    })
        .then(response => {
            console.log('GetPersonas response status:', response.status);
            if (!response.ok) {
                throw new Error(`HTTP error! status: ${response.status}`);
            }
            const contentType = response.headers.get("content-type");
            if (!contentType || !contentType.includes("application/json")) {
                throw new TypeError("Response was not JSON");
            }
            return response.json();
        })
        .then(result => {
            console.log('GetPersonas result:', result);
            if (result.success) {
                const personas = result.data;
                console.log('Number of personas found:', personas.length);
                let html = '';
                
                if (personas.length === 0) {
                    html = '<p style="text-align: center; color: #6b7280; padding: 40px;">No personas found. Click "Create Persona" to add one.</p>';
                } else {
                    personas.forEach(persona => {
                        html += `
                            <div class="persona-card" onclick="viewPersona('${persona.id}')" style="cursor: pointer;">
                                <div class="persona-card-header">
                                    <div class="persona-card-name">${persona.name || 'Unnamed'}</div>
                                    <div class="persona-card-actions">
                                        <button onclick="event.stopPropagation(); editPersona('${persona.id}')" title="Edit Persona"><i class="ph ph-pencil-simple"></i></button>
                                        <button onclick="event.stopPropagation(); deletePersona('${persona.id}')" title="Delete Persona"><i class="ph ph-trash"></i></button>
                                    </div>
                                </div>
                                <div class="persona-card-info">${persona.designation || 'No designation'} ${persona.age ? '• Age: ' + persona.age : ''}</div>
                            </div>
                        `;
                    });
                }
                
                document.getElementById('personasListContent').innerHTML = html;
            } else {
                console.error('GetPersonas failed:', result.message);
                document.getElementById('personasListContent').innerHTML = '<p style="text-align: center; color: #ef4444;">Error loading personas: ' + result.message + '</p>';
            }
        })
        .catch(error => {
            console.error('Error loading personas list:', error);
            document.getElementById('personasListContent').innerHTML = '<p style="text-align: center; color: #ef4444;">An error occurred: ' + error.message + '</p>';
        });
}

function viewPersona(id) {
    closePersonasListModal();
    openPersonaModal(id, true); // true = view mode
}

function editPersona(id) {
    closePersonasListModal();
    openPersonaModal(id, false); // false = edit mode
}

function deletePersona(id) {
    Swal.fire({
        title: 'Delete Persona?',
        text: 'Are you sure you want to delete this persona? This action cannot be undone.',
        icon: 'warning',
        showCancelButton: true,
        confirmButtonColor: '#dc3545',
        cancelButtonColor: '#6c757d',
        confirmButtonText: 'Yes, delete it',
        cancelButtonText: 'Cancel'
    }).then((result) => {
        if (result.isConfirmed) {
            fetch(`/crm/ClientCompany/DeletePersona?id=${id}`, {
                method: 'DELETE',
                headers: {
                    'X-Requested-With': 'XMLHttpRequest'
                }
            })
            .then(response => response.json())
            .then(data => {
                if (data.success) {
                    Swal.fire({
                        icon: 'success',
                        title: 'Deleted!',
                        text: data.message,
                        confirmButtonColor: '#000',
                        timer: 2000,
                        showConfirmButton: false
                    });
                    loadPersonasList();
                } else {
                    Swal.fire({
                        icon: 'error',
                        title: 'Error',
                        text: data.message,
                        confirmButtonColor: '#000'
                    });
                }
            })
            .catch(error => {
                console.error('Error:', error);
                Swal.fire({
                    icon: 'error',
                    title: 'Error',
                    text: 'An error occurred while deleting the persona',
                    confirmButtonColor: '#000'
                });
            });
        }
    });
}
