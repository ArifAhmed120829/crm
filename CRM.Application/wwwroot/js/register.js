function verifyEmail() {
    var email = document.querySelector('input[name="Email"]').value;
    if (!email || email.indexOf('@') === -1) {
        alert('Please enter a valid email address');
        return;
    }
    document.getElementById('emailDisplay').textContent = email;
    document.getElementById('emailDisplay2').textContent = email;
    document.getElementById('step1').style.display = 'none';
    document.getElementById('step2').style.display = 'block';
}

function verifyCode() {
    var code = document.getElementById('verificationCode').value;
    if (!code || code.trim() === '') {
        alert('Please enter the verification code');
        return;
    }
    
    // In production, you would verify the code with the backend here
    // For now, we'll just proceed to the next step
    document.getElementById('step2').style.display = 'none';
    document.getElementById('step3').style.display = 'block';
}

document.addEventListener('DOMContentLoaded', function() {
    var password = document.getElementById('password');
    if (password) {
        password.addEventListener('input', function() {
            var value = this.value;
            document.getElementById('confirmPassword').value = value;
            
            var lengthValid = value.length >= 8;
            var reqLength = document.getElementById('req-length');
            if (lengthValid) {
                reqLength.classList.add('valid');
                reqLength.classList.remove('invalid');
            } else {
                reqLength.classList.remove('valid');
                if (value.length > 0) {
                    reqLength.classList.add('invalid');
                } else {
                    reqLength.classList.remove('invalid');
                }
            }
            
            var lowercaseValid = /[a-z]/.test(value);
            var reqLowercase = document.getElementById('req-lowercase');
            if (lowercaseValid) {
                reqLowercase.classList.add('valid');
                reqLowercase.classList.remove('invalid');
            } else {
                reqLowercase.classList.remove('valid');
                if (value.length > 0) {
                    reqLowercase.classList.add('invalid');
                } else {
                    reqLowercase.classList.remove('invalid');
                }
            }
            
            var uppercaseValid = /[A-Z]/.test(value);
            var reqUppercase = document.getElementById('req-uppercase');
            if (uppercaseValid) {
                reqUppercase.classList.add('valid');
                reqUppercase.classList.remove('invalid');
            } else {
                reqUppercase.classList.remove('valid');
                if (value.length > 0) {
                    reqUppercase.classList.add('invalid');
                } else {
                    reqUppercase.classList.remove('invalid');
                }
            }
            
            var specialValid = /[\d\W\s]/.test(value);
            var reqSpecial = document.getElementById('req-special');
            if (specialValid) {
                reqSpecial.classList.add('valid');
                reqSpecial.classList.remove('invalid');
            } else {
                reqSpecial.classList.remove('valid');
                if (value.length > 0) {
                    reqSpecial.classList.add('invalid');
                } else {
                    reqSpecial.classList.remove('invalid');
                }
            }
        });
    }
});
