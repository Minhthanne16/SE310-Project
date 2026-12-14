# Luồng nghiệp vụ cấp cao

Các luồng này diễn đạt bằng chữ để làm nguồn cho đặc tả tính năng sau này. Chúng không đặt ra route hay thứ tự màn hình.

## 1. Mở đợt và đăng ký đề tài

1. Giáo vụ tạo và vận hành đợt khóa luận, quản lý người tham gia và mốc liên quan; trước khi mở đợt Nháp phải có ba mốc đầu hợp lệ theo PDR-067 (thay PDR-032; Giáo vụ nhập ngày bắt đầu thì hệ thống tự điền các mốc, mốc 4–9 có thể cấu hình sau) và hạn trễ riêng cho từng mốc bật “Cho nộp trễ” theo PDR-041, đồng thời kiểm tra mỗi Sinh viên chỉ thuộc một đợt đang diễn ra theo PDR-029. Nếu thiếu Sinh viên/Giảng viên, cảnh báo nhưng vẫn cho mở theo PDR-033.
2. Giảng viên thêm/sửa/xóa đề tài trong mốc "GV gửi đề tài"; hết mốc thì cả ba thao tác bị khóa kể cả chưa công bố. Sau hạn GV gửi đề tài, Giáo vụ đóng và công bố danh sách thủ công trước khi hết hạn đăng ký; không công bố sớm. Công bố xong, đề tài GV chỉ xem và Sinh viên mới được ghi danh/đề xuất trong hạn đăng ký. Công bố sau hạn đăng ký bị chặn (PDR-048/053/064, OQ-025(c)).
3. Nhóm Sinh viên đăng ký đề tài công bố; hệ thống chỉ nhận một đăng ký hợp lệ đầu tiên. Số Sinh viên tối đa mỗi nhóm theo cấu hình của đợt (PDR-069). Đề tài GV có thể kèm Sinh viên giữ chỗ, người được ghi tên phải xác nhận trong thời gian đăng ký, từ chối hoặc hết hạn thì chỗ mở lại (PDR-068).
   Khi đợt còn mở đăng ký và nhóm chưa nộp đề cương, chỉ đại diện được hủy ghi danh cho cả nhóm (cả nhóm thống nhất ngoài hệ thống); đề tài trở lại `Chưa đăng ký`, nhóm giữ nguyên để ghi danh lại, lần cũ còn lịch sử (PDR-047).
4. Hoặc nhóm đề xuất đề tài cùng giảng viên hướng dẫn. Giảng viên chấp nhận hoặc từ chối kèm lý do.
   Khi đề xuất còn chờ, nhóm có thể hủy; đề xuất được giữ `Đã hủy` trong lịch sử và rời danh sách chờ của Giảng viên (PDR-012).
   Nhóm giữ nguyên thành viên/đại diện; nếu đợt vẫn mở đăng ký và không có đăng ký/đề xuất khác đang hoạt động, nhóm có thể tạo đề xuất mới ngay sau khi hủy (PDR-012).
   Khi đóng đăng ký, hệ thống tự hủy mọi đề xuất còn `Chờ GV duyệt` thành `Đã hủy`, giữ nhóm/lịch sử; GV không xử lý được đơn chờ sau hạn (PDR-064).
5. Đề tài có nhóm đăng ký hợp lệ chuyển sang `Đã đăng ký` và giữ trạng thái này đến hết hạn đăng ký, dù đã nộp hoặc được duyệt đề cương. Khi hết thời gian đăng ký, tác vụ tự động lưu `Đang thực hiện` cho đề tài có nhóm (kể cả chưa nộp hoặc chưa duyệt đề cương) và `Không có nhóm` cho đề tài còn trống kèm lịch sử, kể cả không có truy cập; nộp/duyệt đề cương là tiến độ tài liệu riêng (PDR-049/064, OQ-025(d)).
6. Giáo vụ chỉ kết thúc đợt khi mọi đề tài trong đợt đã `Đã hoàn tất`, `Không đủ điều kiện công bố` hoặc `Không có nhóm`; còn đề tài chưa kết thúc thì thao tác bị chặn và liệt kê để xử lý (PDR-031, mở rộng ở PDR-048 mục 5).
7. Nếu sao chép từ đợt cũ, Giáo vụ nhận một đợt Nháp mới với khung chín mốc/cờ “Cho nộp trễ”, cấu hình điểm (bốn hệ số, ngưỡng lệch và bốn cận xếp loại) và `maxGroupSize` lấy từ đợt nguồn theo [PDR-082 §3](../decisions/PDR-082-chot-quyet-dinh-nen-tang-va-dot-khoa-luan.md) (bổ sung PDR-034). Không sao chép ngày/giờ, hạn trễ, người, gán mẫu, đề tài/nhóm/phân công/hội đồng/lịch/bài nộp/phiếu điểm/kết quả/thông báo/lịch sử nghiệp vụ; nhập hoặc gán riêng ở đợt mới trước khi vận hành (PDR-034/041/067). Tạo mới không chọn nguồn vẫn dùng mặc định theo chương trình của PDR-065/069; không dùng mặc định chương trình thay cấu hình nguồn trong thao tác sao chép. Quyền sửa defaults và các nhánh chưa chốt của OQ-033(e/f) vẫn giữ mở.

## 2. Thực hiện và quản lý tài liệu

1. Thành viên của nhóm nộp đề cương PDF tối đa 20 MB; báo cáo giữa kỳ/cuối kỳ và bản khóa luận tuân theo cùng giới hạn định dạng/dung lượng (PDR-039/040).
2. GVHD nhận xét và có thể tạo các yêu cầu chỉnh sửa. Nhóm nộp một phiên bản đề cương mới cho cả lần sửa; GVHD xác nhận hoàn tất từng yêu cầu (PDR-013).
3. Chỉ khi mọi yêu cầu chỉnh sửa liên quan đã hoàn tất, GVHD mới duyệt bản đề cương hiện hành; duyệt hoàn tất chặng Đề cương, đề tài vẫn `Đang thực hiện` (đã chuyển khi hết hạn đăng ký, PDR-049).
4. Nhóm nộp các phiên bản khóa luận; hệ thống giữ lịch sử các lần nộp. Với mốc bật “Cho nộp trễ”, bài sau hạn thường được nhận và gắn nhãn đến hết hạn trễ riêng của mốc (PDR-041). Mọi phiên bản tài liệu vẫn được giữ sau khi đợt kết thúc (PDR-042).
5. Nhóm hoặc hệ thống chốt bản cuối. Khi quá hạn mà chưa có bản nộp, xử lý ngoại lệ theo PDR-011; không tự chốt khi không có bản.
6. Nếu đến hạn mà nhóm chưa nộp bản khóa luận nào, kết quả chờ xử lý ngoại lệ; Giáo vụ có thể cấp hạn nộp bổ sung riêng cho nhóm **một lần**, đặt hạn và ghi lý do. Nếu hết hạn bổ sung vẫn không có bản, Giáo vụ có thể kết thúc “Không đủ điều kiện công bố” kèm lý do từ `Đang thực hiện`, `Đang cho điểm`, `Có lệch điểm`, `Đã cho điểm` hoặc trực tiếp từ `Đã xác nhận` mà không phải hủy xác nhận. Giữ nguyên điểm, xác nhận và lịch sử cũ; không công bố điểm và không tự đánh không đạt (PDR-011, OQ-031 đã chốt).
7. Nếu có bản nộp trong hạn bổ sung, nhóm tự chốt bản cuối hoặc hệ thống chốt bản mới nhất khi hết hạn bổ sung; lưu lịch sử chốt (PDR-011).
8. Đề tài đã được Giáo vụ kết thúc `Không đủ điều kiện công bố` không mở lại bằng thao tác thông thường (PDR-011).

## 3. Phân công và bảo vệ

1. Phân công phản biện và lập hội đồng làm trong tab Đánh giá của đợt, chỉ chọn Giảng viên có vai trò Phản biện/Hội đồng của đợt (PDR-070). Từ khi đề cương đã được GVHD duyệt, Giáo vụ có thể phân công Giảng viên phản biện, không cần chờ báo cáo giữa kỳ/cuối kỳ (PDR-021); đề tài cũng có thể được gán vào hội đồng. Giảng viên phản biện chỉ được nhập điểm sau khi nhóm nộp báo cáo cuối kỳ, không cần chốt bản cuối sau bảo vệ (PDR-022). Từ phiếu phản biện đầu tiên, khóa đổi người được phân công (PDR-023). Mỗi đề tài một Giảng viên phản biện; "Tự gợi ý" chỉ điền sẵn, Giáo vụ xác nhận mới lưu (PDR-062).
2. Giáo vụ tạo hội đồng gồm chủ tịch và thư ký, một ngày và một phòng, xếp các đề tài đã duyệt đề cương, nhập giờ bắt đầu/kết thúc cho từng lượt (có thể điền sẵn rồi sửa) và công bố lịch; trùng phòng/giảng viên bị chặn khi lưu và công bố (PDR-014/015/017, PDR-063).
3. Sinh viên xem lịch; các giảng viên được phân công xem dữ liệu cần thiết để thực hiện nhiệm vụ.
4. Sau công bố và trước khi có điểm hội đồng, Giáo vụ có thể sửa giờ/phòng/hội đồng có lý do, kiểm tra lại xung đột, lưu lịch sử và thông báo người bị ảnh hưởng (PDR-018); cũng có thể hủy lịch với lý do/lịch sử/thông báo (PDR-019). Sau khi có điểm, giờ/phòng bị khóa sửa trực tiếp, chỉ ghi đính chính có lý do và giữ lịch gốc; không hủy lịch hoặc thay Chủ tịch/Thư ký bằng thao tác thường (PDR-020).

## 4. Chấm, xác nhận và công bố kết quả

1. Giảng viên hướng dẫn, phản biện, chủ tịch và thư ký có các phiếu điểm riêng cho từng Sinh viên.
   Thư ký nhập điểm cho cả Chủ tịch và Thư ký; Chủ tịch được sửa phiếu hội đồng theo PDR-066, phạm vi sửa khi không lệch còn OQ-034(a). Không có bước Chủ tịch xác nhận hay trả lại (PDR-050).
2. Nhóm nộp báo cáo cuối kỳ không làm đề tài rời `Đang thực hiện`; khi giảng viên nhập điểm đầu tiên thì đề tài chuyển `Đang cho điểm`. Khi mọi Sinh viên đủ bốn điểm, hệ thống tính điểm tổng kết và chuyển đề tài `Đã cho điểm`, hoặc `Có lệch điểm` nếu có điểm lệch so với điểm khóa luận có hệ số chưa làm tròn (PDR-066). Chặn lưu khi phiếu đang nhập bị lệch; nếu phiếu đang nhập không lệch nhưng phát hiện phiếu khác lệch thì lưu, gắn cờ và tự thông báo người có điểm lệch (cả Chủ tịch và Thư ký nếu lệch điểm hội đồng). Giáo vụ có thể nhắc thủ công đúng những người này; không gửi Sinh viên. Đề tài còn lệch không xác nhận được (PDR-049/066).
3. Giáo vụ kiểm tra điểm từng Sinh viên rồi xác nhận kết quả **theo cả nhóm đề tài** (từng đề tài hoặc theo lô); đề tài `Đã xác nhận` khóa điểm, chỉ hủy xác nhận được trước công bố, có lý do (PDR-005, PDR-049).
4. Giáo vụ công bố kết quả đề tài `Đã xác nhận` khi nhóm đã chốt bản khóa luận cuối hoặc đã hết hạn chốt **và có bản khóa luận**; không công bố trường hợp chưa có bản đang chờ ngoại lệ hoặc `Không đủ điều kiện công bố` (PDR-011/059). Công bố xong đề tài `Đã hoàn tất`. Sinh viên xem điểm của mình sau công bố.

Quy tắc chuyển trạng thái và điều kiện cụ thể nằm trong [BUSINESS_RULES.md](BUSINESS_RULES.md).
