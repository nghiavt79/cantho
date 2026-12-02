$(document).ready(function () {

    $(".GioHang").hover(
        function () { $(this).find(".button-group").show(); },
        function () { $(this).find(".button-group").hide(); }
    );

    $("#product-detail p, #product-detail span, #product-detail div").removeAttr("style");
    $("#information p, #information span, #information div").removeAttr("style");
    $("#reviews p, #reviews span, #reviews div").removeAttr("style");

    $(".ui-tabViewNav li").click(function () {
        $(".ui-tabViewNav li").removeClass("selected");
        $(this).addClass("selected");

        $(".ChiTietNhaTuVanTab").hide();
        $("#" + $(this).find("a").attr("href")).show();
        return false;
    });

    $("#btnHoanTat").click(function () {
        alert("Đánh giá gửi thành công. Cám ơn đánh giá của bạn.");
    });

    // ====== INIT OWL ======
    $(".owl-carousel").owlCarousel({
        items: 4,
        loop: true,
        nav: true,
        dots: false,
        margin: 30,
        autoplay: true,
        autoplayTimeout: 3000,
        autoplayHoverPause: true,
        responsive: {
            0: { items: 2 },
            600: { items: 4 },
            1000: { items: 4 }
        }
    });

});


// L17 (phản hồi 01/12/2026): bảng giá dạng HTML (vd nhiều gói) – gắn nhãn cột vào từng ô
// để trên điện thoại CSS hiện mỗi dòng (mỗi gói) thành một thẻ giá.
document.addEventListener('DOMContentLoaded', function () {
    document.querySelectorAll('.price-html table').forEach(function (table) {
        var rows = table.querySelectorAll('tr');
        if (rows.length < 2) return;
        var head = rows[0];
        var labels = Array.prototype.map.call(head.children, function (c) { return c.textContent.trim(); });
        if (!labels.length) return;
        table.classList.add('price-cards');
        head.classList.add('price-cards__head');
        for (var i = 1; i < rows.length; i++) {
            Array.prototype.forEach.call(rows[i].children, function (cell, j) {
                if (labels[j]) cell.setAttribute('data-label', labels[j]);
            });
        }
    });
});
