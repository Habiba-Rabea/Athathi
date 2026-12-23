// Re-saves the chosen photo as a real JPEG before upload, so its content always matches its name
// (and large photos stay under the 5 MB limit).
document.addEventListener("submit", function (e) {
    var form = e.target, input = form.querySelector('input[type="file"][name="image"]');
    if (!input || !input.files.length || form.dataset.ready) return;
    e.preventDefault();
    var file = input.files[0];
    function send() { form.dataset.ready = "1"; form.submit(); }
    createImageBitmap(file).then(function (img) {
        var k = Math.min(1, 2000 / Math.max(img.width, img.height));
        var canvas = document.createElement("canvas");
        canvas.width = Math.round(img.width * k);
        canvas.height = Math.round(img.height * k);
        var g = canvas.getContext("2d");
        g.fillStyle = "#fff";
        g.fillRect(0, 0, canvas.width, canvas.height);
        g.drawImage(img, 0, 0, canvas.width, canvas.height);
        canvas.toBlob(function (blob) {
            if (blob) {
                var data = new DataTransfer();
                data.items.add(new File([blob], "photo.jpg", { type: "image/jpeg" }));
                input.files = data.files;
            }
            send();
        }, "image/jpeg", 0.9);
    }).catch(send); // not readable as an image: let the server explain
});
